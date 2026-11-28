using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Integrations;
using Moku.Scene;
using QRCoder;

namespace Moku.Services;

internal sealed class PhoneShareService : IDisposable
{
	private sealed class PrefixedStream(byte[] prefix, Stream rest) : Stream()
	{
		private int _offset;

		public override bool CanRead => true;

		public override bool CanSeek => false;

		public override bool CanWrite => false;

		public override long Length
		{
			get
			{
				throw new NotSupportedException();
			}
		}

		public override long Position
		{
			get
			{
				throw new NotSupportedException();
			}
			set
			{
				throw new NotSupportedException();
			}
		}

		public override int Read(byte[] buffer, int offset, int count)
		{
			if (_offset < prefix.Length)
			{
				int num = Math.Min(count, prefix.Length - _offset);
				Array.Copy(prefix, _offset, buffer, offset, num);
				_offset += num;
				return num;
			}
			return rest.Read(buffer, offset, count);
		}

		public override void Flush()
		{
		}

		public override long Seek(long offset, SeekOrigin origin)
		{
			throw new NotSupportedException();
		}

		public override void SetLength(long value)
		{
			throw new NotSupportedException();
		}

		public override void Write(byte[] buffer, int offset, int count)
		{
			throw new NotSupportedException();
		}
	}

	private const long MaxUploadBytes = 4294967296L;

	private const long MaxSessionUploadBytes = 17179869184L;

	private const int MaxTextBytes = 65536;

	private const int MaxConnections = 6;

	private static readonly TimeSpan IoTimeout = TimeSpan.FromMinutes(10L);

	private static readonly TimeSpan HeadTimeout = TimeSpan.FromSeconds(15L);

	private readonly object _gate = new object();

	private readonly SemaphoreSlim _connections = new SemaphoreSlim(6, 6);

	private int _connRefs = 1;

	private bool _disposed;

	private TcpListener? _listener;

	private void ReleaseConnectionRef()
	{
		if (Interlocked.Decrement(ref _connRefs) == 0)
		{
			_connections.Dispose();
		}
	}

	private string _token = "";

	private long _sessionUploadBytes;

	private Func<IReadOnlyList<ShelfItem>> _items = () => Array.Empty<ShelfItem>();

	private Func<PhonePageExtras> _extras = () => PhonePageExtras.None;

	public bool IsActive { get; private set; }

	public bool NetworkIsPublic { get; private set; }

	public string Url { get; private set; } = "";

	public bool[][] Modules { get; private set; } = Array.Empty<bool[]>();

	public int Downloads { get; private set; }

	public int Uploads { get; private set; }

	public static string UploadFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Moku");

	public event Action<string>? Uploaded;

	public event Action<string>? TextReceived;

	public event Action? Changed;

	public bool Start(Func<IReadOnlyList<ShelfItem>> items, Func<PhonePageExtras> extras)
	{
		lock (_gate)
		{
			if (_disposed)
			{
				return false;
			}
			if (IsActive)
			{
				return true;
			}
			IPAddress address = LanAddress();
			if (address == null)
			{
				Log.Write("Phone share: no Wi-Fi or Ethernet address to serve on");
				return false;
			}
			try
			{
				TcpListener listener = new TcpListener(IPAddress.Any, 0);
				listener.Start(8);
				_listener = listener;
				_items = items;
				_extras = extras;
				_token = Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
				int port = ((IPEndPoint)listener.LocalEndpoint).Port;
				Url = $"http://{address}:{port}/s/{_token}/";
				Modules = QrModules(Url);
				int downloads = (Uploads = 0);
				Downloads = downloads;
				_sessionUploadBytes = 0L;
				IsActive = true;
				NetworkIsPublic = false;
				Interlocked.Increment(ref _connRefs);
				try
				{
					Task.Run(() => AcceptLoopAsync(listener));
				}
				catch
				{
					ReleaseConnectionRef();
					throw;
				}
				Log.Write("Phone share on " + Url);
				Task.Run(delegate
				{
					if (IsPublicNetwork(address))
					{
						lock (_gate)
						{
							if (!IsActive || _listener != listener)
							{
								return;
							}
							NetworkIsPublic = true;
						}
						Log.Write("Phone share: the network is Public, and Windows turns phones away there");
						this.Changed?.Invoke();
					}
				});
				return true;
			}
			catch (SocketException ex)
			{
				Log.Write("Phone share could not listen: " + ex.Message);
				return false;
			}
		}
	}

	public void Stop()
	{
		StopCore(disposing: false);
	}

	private void StopCore(bool disposing)
	{
		bool releaseConn = false;
		lock (_gate)
		{
			if (disposing && !_disposed)
			{
				_disposed = true;
				releaseConn = true;
			}
			if (IsActive)
			{
				IsActive = false;
				Url = "";
				Modules = Array.Empty<bool[]>();
				_token = "";
				try
				{
					_listener?.Stop();
				}
				catch (SocketException)
				{
				}
				_listener = null;
			}
		}
		if (releaseConn)
		{
			ReleaseConnectionRef();
		}
	}

	private async Task AcceptLoopAsync(TcpListener listener)
	{
		try
		{
			while (true)
			{
				TcpClient client;
				try
				{
					client = await listener.AcceptTcpClientAsync();
				}
				catch (Exception ex) when (((ex is SocketException || ex is ObjectDisposedException || ex is InvalidOperationException) ? 1 : 0) != 0)
				{
					break;
				}
				if (!_connections.Wait(0))
				{
					client.Dispose();
					continue;
				}
				Interlocked.Increment(ref _connRefs);
				try
				{
					Task.Run(delegate
					{
						try
						{
							Handle(client);
						}
						catch (Exception ex2)
						{
							Log.Write("Phone share request failed: " + ex2.Message);
						}
						finally
						{
							client.Dispose();
							_connections.Release();
							ReleaseConnectionRef();
						}
					});
				}
				catch
				{
					client.Dispose();
					_connections.Release();
					ReleaseConnectionRef();
					throw;
				}
			}
		}
		finally
		{
			ReleaseConnectionRef();
		}
	}

	private void Handle(TcpClient client)
	{
		client.SendTimeout = (int)IoTimeout.TotalMilliseconds;
		using NetworkStream networkStream = client.GetStream();
		networkStream.ReadTimeout = (int)HeadTimeout.TotalMilliseconds;
		byte[] leftover;
		HttpHead httpHead = ReadHead(networkStream, out leftover);
		if ((object)httpHead == null)
		{
			Send(networkStream, 400, "bad request");
			return;
		}
		networkStream.ReadTimeout = (int)IoTimeout.TotalMilliseconds;
		if (!TokenMatches(httpHead.Path, out string route))
		{
			Send(networkStream, 404, "not found");
			return;
		}
		PrefixedStream body = new PrefixedStream(leftover, networkStream);
		(string, string) tuple = (httpHead.Method, route);
		var (text, _) = tuple;
		if (!(text == "GET") && !(text == "HEAD"))
		{
			if (text == "POST")
			{
				string item = tuple.Item2;
				if (item == "upload")
				{
					Upload(networkStream, httpHead, body);
					return;
				}
				if (item == "text")
				{
					Text(networkStream, httpHead, body);
					return;
				}
			}
		}
		else
		{
			string item = tuple.Item2;
			if (item == "")
			{
				SendHtml(networkStream, Page());
				return;
			}
			if (route.StartsWith("f/", StringComparison.Ordinal) && int.TryParse(route.Substring(2), out var result))
			{
				SendFile(networkStream, result, httpHead.Method == "HEAD");
				return;
			}
			if (item == "clips")
			{
				SendClips(networkStream);
				return;
			}
		}
		Send(networkStream, 404, "not found");
	}

	private bool TokenMatches(string path, out string route)
	{
		route = "";
		string token = _token;
		if (token.Length == 0 || !path.StartsWith("/s/", StringComparison.Ordinal))
		{
			return false;
		}
		int num = path.IndexOf('/', 3);
		if (num < 0)
		{
			return false;
		}
		byte[] bytes = Encoding.ASCII.GetBytes(path.Substring(3, num - 3));
		byte[] bytes2 = Encoding.ASCII.GetBytes(token);
		if (bytes.Length != bytes2.Length || !CryptographicOperations.FixedTimeEquals(bytes, bytes2))
		{
			return false;
		}
		route = path.Substring(num + 1);
		return true;
	}

	private string Page(string message = "")
	{
		PhonePageExtras extras;
		try
		{
			extras = _extras();
		}
		catch (Exception ex)
		{
			Log.Write("Phone page extras: " + ex.Message);
			extras = PhonePageExtras.None;
		}
		return PhonePage.Html(Files(), message, extras);
	}

	private void SendClips(Stream stream)
	{
		PhonePageExtras phonePageExtras;
		try
		{
			phonePageExtras = _extras();
		}
		catch (Exception ex)
		{
			Log.Write("Phone page extras: " + ex.Message);
			phonePageExtras = PhonePageExtras.None;
		}
		stream.Write(MiniHttp.Response(200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(PhonePage.ClipsJson(phonePageExtras.Clips))));
	}

	private IReadOnlyList<PhoneFile> Files()
	{
		return (from i in _items()
			select new PhoneFile(i.Name, i.IsDirectory ? 0 : SafeLength(i.Path), i.IsDirectory)).ToArray();
	}

	private static long SafeLength(string path)
	{
		try
		{
			return new FileInfo(path).Length;
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			return 0L;
		}
	}

	private void SendFile(NetworkStream stream, int index, bool headOnly)
	{
		IReadOnlyList<ShelfItem> readOnlyList = _items();
		if (index < 0 || index >= readOnlyList.Count || readOnlyList[index].IsDirectory)
		{
			Send(stream, 404, "not on the shelf");
			return;
		}
		ShelfItem shelfItem = readOnlyList[index];
		FileStream fileStream;
		try
		{
			fileStream = new FileStream(shelfItem.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Send(stream, 404, "file is gone");
			return;
		}
		using (fileStream)
		{
			string value = Uri.EscapeDataString(shelfItem.Name);
			byte[] bytes = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: {fileStream.Length}\r\nContent-Disposition: attachment; filename*=UTF-8''{value}\r\nConnection: close\r\nCache-Control: no-store\r\n\r\n");
			stream.Write(bytes);
			if (!headOnly)
			{
				fileStream.CopyTo(stream);
			}
		}
		lock (_gate)
		{
			Downloads++;
		}
		this.Changed?.Invoke();
	}

	private void Upload(NetworkStream stream, HttpHead head, Stream body)
	{
		string text = head.MultipartBoundary();
		if (text == null)
		{
			Send(stream, 400, "expected a multipart form");
			return;
		}
		long num = Math.Min(4294967296L, 17179869184L - Interlocked.Read(in _sessionUploadBytes));
		if (num <= 0 || head.ContentLength > num + 65536)
		{
			Send(stream, 413, "too much for one session");
			return;
		}
		Directory.CreateDirectory(UploadFolder);
		List<string> saved = new List<string>();
		try
		{
			Multipart.SaveFiles(body, text, delegate(string name)
			{
				string text2 = UniquePath(Path.Combine(UploadFolder, name));
				saved.Add(text2);
				return new FileStream(text2, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536);
			}, num);
		}
		catch (InvalidDataException ex)
		{
			DeleteAll(saved);
			Send(stream, ex.Message.Contains("large") ? 413 : 400, ex.Message);
			return;
		}
		catch (Exception ex2) when (((ex2 is IOException || ex2 is SocketException || ex2 is ObjectDisposedException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			DeleteAll(saved);
			Log.Write("Phone upload cut off: " + ex2.Message);
			return;
		}
		Interlocked.Add(ref _sessionUploadBytes, Math.Max(0L, head.ContentLength));
		lock (_gate)
		{
			Uploads += saved.Count;
		}
		foreach (string item in saved)
		{
			this.Uploaded?.Invoke(item);
		}
		this.Changed?.Invoke();
		SendHtml(stream, Page((saved.Count == 1) ? "Sent 1 file to the PC" : $"Sent {saved.Count} files to the PC"));
	}

	private static void DeleteAll(IEnumerable<string> paths)
	{
		foreach (string path in paths)
		{
			try
			{
				File.Delete(path);
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
			{
				Log.Write("Phone upload: partial file not deleted: " + ex.Message);
			}
		}
	}

	private void Text(NetworkStream stream, HttpHead head, Stream body)
	{
		if (head.ContentLength <= 0 || head.ContentLength > 65536)
		{
			Send(stream, 413, "text too long");
			return;
		}
		byte[] array = new byte[head.ContentLength];
		int i;
		int num;
		for (i = 0; i < array.Length; i += num)
		{
			num = body.Read(array, i, array.Length - i);
			if (num <= 0)
			{
				break;
			}
		}
		string value;
		string text = (MiniHttp.ParseForm(Encoding.UTF8.GetString(array, 0, i)).TryGetValue("text", out value) ? value.Trim() : "");
		if (text.Length == 0)
		{
			SendHtml(stream, Page());
			return;
		}
		this.TextReceived?.Invoke(text);
		SendHtml(stream, Page("Text is on the PC's clipboard"));
	}

	private static string UniquePath(string path)
	{
		if (!File.Exists(path))
		{
			return path;
		}
		string directoryName = Path.GetDirectoryName(path);
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(path);
		string extension = Path.GetExtension(path);
		int num = 2;
		string text;
		while (true)
		{
			text = Path.Combine(directoryName, $"{fileNameWithoutExtension} ({num}){extension}");
			if (!File.Exists(text))
			{
				break;
			}
			num++;
		}
		return text;
	}

	private static HttpHead? ReadHead(NetworkStream stream, out byte[] leftover)
	{
		byte[] array = new byte[16384];
		int num = 0;
		leftover = Array.Empty<byte>();
		while (num < array.Length)
		{
			int num2 = stream.Read(array, num, array.Length - num);
			if (num2 <= 0)
			{
				return null;
			}
			num += num2;
			int num3 = ((ReadOnlySpan<byte>)array.AsSpan(0, num)).IndexOf((ReadOnlySpan<byte>)MiniHttp.HeadTerminator);
			if (num3 >= 0)
			{
				int num4 = num3 + MiniHttp.HeadTerminator.Length;
				leftover = array[num4..num];
				return MiniHttp.ParseHead(Encoding.UTF8.GetString(array, 0, num3));
			}
		}
		return null;
	}

	private static void Send(Stream stream, int status, string text)
	{
		stream.Write(MiniHttp.Response(status, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(text + "\n")));
	}

	private static void SendHtml(Stream stream, string html)
	{
		stream.Write(MiniHttp.Response(200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(html)));
	}

	internal static IPAddress? LanAddress()
	{
		try
		{
			using Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
			socket.Connect(new IPEndPoint(IPAddress.Parse("192.0.2.1"), 9));
			if (socket.LocalEndPoint is IPEndPoint iPEndPoint && IsLan(iPEndPoint.Address) && IsPhysical(iPEndPoint.Address))
			{
				return iPEndPoint.Address;
			}
		}
		catch (SocketException)
		{
		}
		try
		{
			foreach (NetworkInterface item in from n in NetworkInterface.GetAllNetworkInterfaces()
				orderby IsVirtual(n) ? 1 : 0
				select n)
			{
				if (item.OperationalStatus != OperationalStatus.Up)
				{
					continue;
				}
				NetworkInterfaceType networkInterfaceType = item.NetworkInterfaceType;
				if ((networkInterfaceType == NetworkInterfaceType.Loopback || networkInterfaceType == NetworkInterfaceType.Tunnel) ? true : false)
				{
					continue;
				}
				IPInterfaceProperties iPProperties = item.GetIPProperties();
				if (iPProperties.GatewayAddresses.Any((GatewayIPAddressInformation g) => g.Address.AddressFamily == AddressFamily.InterNetwork))
				{
					UnicastIPAddressInformation unicastIPAddressInformation = iPProperties.UnicastAddresses.FirstOrDefault((UnicastIPAddressInformation u) => u.Address.AddressFamily == AddressFamily.InterNetwork);
					if (unicastIPAddressInformation != null)
					{
						return unicastIPAddressInformation.Address;
					}
				}
			}
		}
		catch (NetworkInformationException ex2)
		{
			Log.Write("Network interfaces unavailable: " + ex2.Message);
		}
		return null;
	}

	private static bool IsLan(IPAddress address)
	{
		byte[] addressBytes = address.GetAddressBytes();
		if (addressBytes[0] != 10 && (addressBytes[0] != 172 || addressBytes[1] < 16 || addressBytes[1] > 31) && (addressBytes[0] != 192 || addressBytes[1] != 168))
		{
			if (addressBytes[0] == 169)
			{
				return addressBytes[1] == 254;
			}
			return false;
		}
		return true;
	}

	private static bool IsVirtual(NetworkInterface nic)
	{
		string text = (nic.Description + " " + nic.Name).ToLowerInvariant();
		if (!text.Contains("virtual") && !text.Contains("hyper-v") && !text.Contains("vmware") && !text.Contains("vpn") && !text.Contains("tap-") && !text.Contains("wireguard") && !text.Contains("tailscale") && !text.Contains("zerotier"))
		{
			return text.Contains("vethernet");
		}
		return true;
	}

	private static NetworkInterface? AdapterOf(IPAddress address)
	{
		try
		{
			return NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault((NetworkInterface n) => n.GetIPProperties().UnicastAddresses.Any((UnicastIPAddressInformation u) => u.Address.Equals(address)));
		}
		catch (NetworkInformationException)
		{
			return null;
		}
	}

	private static bool IsPhysical(IPAddress address)
	{
		NetworkInterface networkInterface = AdapterOf(address);
		if (networkInterface != null)
		{
			return !IsVirtual(networkInterface);
		}
		return false;
	}

	internal static bool IsPublicNetwork(IPAddress address)
	{
		try
		{
			int? num = AdapterOf(address)?.GetIPProperties().GetIPv4Properties()?.Index;
			if (!num.HasValue)
			{
				return false;
			}
			using ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher("root\\StandardCimv2", "SELECT InterfaceIndex, NetworkCategory FROM MSFT_NetConnectionProfile");
			foreach (ManagementObject item in managementObjectSearcher.Get())
			{
				using (item)
				{
					if (Convert.ToInt32(item["InterfaceIndex"]) == num && Convert.ToInt32(item["NetworkCategory"]) == 0)
					{
						return true;
					}
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("Network category unknown: " + ex.Message);
		}
		return false;
	}

	public static PhoneShareState DemoState()
	{
		return new PhoneShareState(Active: true, "http://192.168.1.20:52310/s/4f9c1e7ab2d08e35/", QrModules("http://192.168.1.20:52310/s/4f9c1e7ab2d08e35/"), 0, 0);
	}

	internal static bool[][] QrModules(string text)
	{
		using QRCodeGenerator qRCodeGenerator = new QRCodeGenerator();
		using QRCodeData qRCodeData = qRCodeGenerator.CreateQrCode(text, QRCodeGenerator.ECCLevel.L);
		int count = qRCodeData.ModuleMatrix.Count;
		bool[][] array = new bool[count][];
		for (int i = 0; i < count; i++)
		{
			array[i] = new bool[count];
			for (int j = 0; j < count; j++)
			{
				array[i][j] = qRCodeData.ModuleMatrix[i][j];
			}
		}
		return array;
	}

	public void Dispose()
	{
		StopCore(disposing: true);
	}
}
