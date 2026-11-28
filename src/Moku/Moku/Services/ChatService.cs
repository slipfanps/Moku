using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Integrations;
using Moku.Localization;

namespace Moku.Services;

internal sealed class ChatService : IDisposable
{
	private sealed class RunCts
	{
		private readonly CancellationTokenSource _cts = new CancellationTokenSource();

		private int _refs = 2;

		public CancellationToken Token => _cts.Token;

		public void CancelAndRelease()
		{
			_cts.Cancel();
			Release();
		}

		public void Release()
		{
			if (Interlocked.Decrement(ref _refs) == 0)
			{
				_cts.Dispose();
			}
		}
	}

	private sealed class Slot(ChatPlatform platform)
	{
		public string Input = "";

		public RunCts? Cts;

		public int Generation;

		public ChatSource Source = ChatSource.Off(platform);
	}

	private readonly record struct Run(int Generation, CancellationToken Token);

	private const int Capacity = 200;

	private const int NotLiveRecheckSeconds = 60;

	private const int NotLiveQuickChecks = 15;

	private const int NotLiveSlowRecheckSeconds = 180;

	private const int LivePageChunkChars = 16384;

	private const int LiveLinkOverlapChars = 512;

	private const long MaxLivePageChars = 4194304L;

	private const int MaxRetrySeconds = 120;

	private const int MaxMessageBytes = 262144;

	private const int JoinTimeoutSeconds = 12;

	private const int MinPollMs = 1000;

	private const int MaxPollMs = 5000;

	private readonly object _gate = new object();

	private readonly HttpClient _http;

	private readonly Slot _twitchSlot = new Slot(ChatPlatform.Twitch);

	private readonly Slot _youTubeSlot = new Slot(ChatPlatform.YouTube);

	private ChatLog _log = ChatLog.Empty;

	private int _activeCount = 1;

	private bool _disposed;

	private void ReleaseServiceRef()
	{
		if (Interlocked.Decrement(ref _activeCount) == 0)
		{
			_http.Dispose();
		}
	}

	public ChatLog Messages
	{
		get
		{
			lock (_gate)
			{
				return _log;
			}
		}
	}

	public ChatSource Twitch
	{
		get
		{
			lock (_gate)
			{
				return _twitchSlot.Source;
			}
		}
	}

	public ChatSource YouTube
	{
		get
		{
			lock (_gate)
			{
				return _youTubeSlot.Source;
			}
		}
	}

	public event Action? Changed;

	public event Action<ChatMessage>? Received;

	public ChatService()
	{
		HttpClientHandler handler = new HttpClientHandler
		{
			AutomaticDecompression = DecompressionMethods.All,
			UseCookies = false
		};
		_http = new HttpClient(handler)
		{
			Timeout = TimeSpan.FromSeconds(20L)
		};
		_http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/129.0 Safari/537.36");
		_http.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
		_http.DefaultRequestHeaders.Add("Cookie", "SOCS=CAI");
	}

	public void Configure(string twitch, string youTube)
	{
		if (Restart(_twitchSlot, twitch.Trim(), delegate(string input)
		{
			string channel = TwitchChat.Channel(input);
			return (channel == null) ? null : ((Func<Run, Task>)((Run run) => TwitchLoopAsync(channel, run.Generation, run.Token)));
		}, (string input) => TwitchChat.Channel(input) ?? input) | Restart(_youTubeSlot, youTube.Trim(), delegate(string input)
		{
			YouTubeTarget? youTubeTarget = YouTubeChat.Target(input);
			if (!youTubeTarget.HasValue)
			{
				return (Func<Run, Task>?)null;
			}
			YouTubeTarget target = youTubeTarget.GetValueOrDefault();
			return (Run run) => YouTubeLoopAsync(target, run.Generation, run.Token);
		}, (string input) => input))
		{
			RaiseChanged();
		}
	}

	private bool Restart(Slot slot, string input, Func<string, Func<Run, Task>?> loopFor, Func<string, string> channelName)
	{
		RunCts? oldCts;
		RunCts? newCts = null;
		Func<Run, Task>? loop;
		Run run;
		lock (_gate)
		{
			if (_disposed || input == slot.Input)
			{
				return false;
			}
			slot.Input = input;
			oldCts = slot.Cts;
			slot.Cts = null;
			int generation = ++slot.Generation;
			_log = _log.Remove((ChatMessage m) => m.Platform == slot.Source.Platform);
			loop = ((input.Length == 0) ? null : loopFor(input));
			slot.Source = ((input.Length == 0) ? ChatSource.Off(slot.Source.Platform) : ((loop == null) ? new ChatSource(slot.Source.Platform, input, ChatStatus.Invalid) : new ChatSource(slot.Source.Platform, channelName(input), ChatStatus.Connecting)));
			if (loop != null)
			{
				newCts = new RunCts();
				slot.Cts = newCts;
				run = new Run(generation, newCts.Token);
				Interlocked.Increment(ref _activeCount);
			}
			else
			{
				run = default(Run);
			}
		}
		oldCts?.CancelAndRelease();
		if (loop != null && newCts != null)
		{
			try
			{
				Task.Run(() => Guarded(loop, run, newCts));
			}
			catch
			{
				newCts.Release();
				ReleaseServiceRef();
				throw;
			}
		}
		return true;
	}

	private async Task Guarded(Func<Run, Task> loop, Run run, RunCts cts)
	{
		try
		{
			await loop(run);
		}
		catch (OperationCanceledException) when (run.Token.IsCancellationRequested)
		{
		}
		catch (Exception ex2)
		{
			Log.Write("Chat reader stopped: " + ex2.Message);
		}
		finally
		{
			cts.Release();
			ReleaseServiceRef();
		}
	}

	public void Seed(IEnumerable<ChatMessage> messages)
	{
		lock (_gate)
		{
			foreach (ChatMessage message in messages)
			{
				_log = _log.Add(message, 200);
			}
			_twitchSlot.Source = new ChatSource(ChatPlatform.Twitch, "moku", ChatStatus.Live);
			_youTubeSlot.Source = new ChatSource(ChatPlatform.YouTube, "@moku", ChatStatus.Live);
		}
		RaiseChanged();
	}

	public void Inject(ChatMessage message)
	{
		lock (_gate)
		{
			_log = _log.Add(message, 200);
		}
		RaiseChanged();
		try
		{
			this.Received?.Invoke(message);
		}
		catch (Exception ex)
		{
			Log.Write("Chat message handler: " + ex.Message);
		}
	}

	private static int Backoff(int failures)
	{
		return Math.Min(120, 2 << Math.Min(failures, 6));
	}

	private async Task TwitchLoopAsync(string channel, int generation, CancellationToken token)
	{
		int failures = 0;
		while (!token.IsCancellationRequested)
		{
			try
			{
				failures = ((!(await TwitchSessionAsync(channel, generation, token))) ? (failures + 1) : 0);
			}
			catch (OperationCanceledException) when (token.IsCancellationRequested)
			{
				break;
			}
			catch (Exception ex2)
			{
				if (failures++ == 0)
				{
					Log.Write("Twitch chat: " + ex2.Message);
				}
				SetSource(_twitchSlot, generation, (ChatSource s) => s with
				{
					Status = ChatStatus.Failed,
					Detail = Loc.T("Twitch cannot be reached.")
				});
			}
			try
			{
				await Task.Delay(TimeSpan.FromSeconds((failures == 0) ? 2 : Backoff(failures)), token);
			}
			catch (OperationCanceledException)
			{
				break;
			}
		}
	}

	private async Task<bool> TwitchSessionAsync(string channel, int generation, CancellationToken token)
	{
		using ClientWebSocket socket = new ClientWebSocket();
		socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(30L);
		await socket.ConnectAsync(new Uri("wss://irc-ws.chat.twitch.tv:443"), token);
		foreach (string item in TwitchChat.Handshake(channel, Random.Shared.Next(10000, 99999)))
		{
			await SendAsync(socket, item, token);
		}
		bool joined = false;
		byte[] buffer = new byte[16384];
		using CancellationTokenSource joinTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
		joinTimeout.CancelAfter(TimeSpan.FromSeconds(12L));
		while (!token.IsCancellationRequested)
		{
			string text;
			try
			{
				text = await ReceiveAsync(socket, buffer, joined ? token : joinTimeout.Token);
			}
			catch (OperationCanceledException) when (!token.IsCancellationRequested)
			{
				SetSource(_twitchSlot, generation, (ChatSource s) => s with
				{
					Status = ChatStatus.Failed,
					Detail = Loc.T("That channel does not exist, or Twitch did not answer.")
				});
				return false;
			}
			if (text == null)
			{
				return joined;
			}
			string[] array = text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
			foreach (string text2 in array)
			{
				TwitchLine parsed = TwitchChat.Parse(text2, DateTimeOffset.Now);
				switch (parsed.Kind)
				{
				case TwitchLineKind.Ping:
					await SendAsync(socket, TwitchChat.Pong(text2), token);
					break;
				case TwitchLineKind.Joined:
					if (!joined)
					{
						joined = true;
						Log.Write("Twitch chat: joined #" + channel);
						SetSource(_twitchSlot, generation, (ChatSource s) => s with
						{
							Status = ChatStatus.Live,
							Detail = ""
						});
					}
					break;
				case TwitchLineKind.Message:
				{
					ChatMessage message = parsed.Message;
					if ((object)message != null)
					{
						Add(_twitchSlot, generation, message, live: true);
					}
					break;
				}
				case TwitchLineKind.Delete:
					Remove(_twitchSlot, generation, (ChatMessage m) => m.Platform == ChatPlatform.Twitch && m.Id == parsed.Text);
					break;
				case TwitchLineKind.ClearUser:
					Remove(_twitchSlot, generation, (ChatMessage m) => m.Platform == ChatPlatform.Twitch && m.Login == parsed.Text);
					break;
				case TwitchLineKind.ClearAll:
					Remove(_twitchSlot, generation, (ChatMessage m) => m.Platform == ChatPlatform.Twitch);
					break;
				case TwitchLineKind.Notice:
					if (!joined)
					{
						SetSource(_twitchSlot, generation, (ChatSource s) => s with
						{
							Status = ChatStatus.Failed,
							Detail = parsed.Text
						});
					}
					break;
				case TwitchLineKind.Reconnect:
					return joined;
				}
			}
		}
		return joined;
	}

	private static Task SendAsync(ClientWebSocket socket, string line, CancellationToken token)
	{
		return socket.SendAsync(Encoding.UTF8.GetBytes(line + "\r\n"), WebSocketMessageType.Text, endOfMessage: true, token);
	}

	private static async Task<string?> ReceiveAsync(ClientWebSocket socket, byte[] buffer, CancellationToken token)
	{
		using MemoryStream text = new MemoryStream();
		WebSocketReceiveResult webSocketReceiveResult;
		do
		{
			webSocketReceiveResult = await socket.ReceiveAsync(buffer, token);
			if (webSocketReceiveResult.MessageType == WebSocketMessageType.Close)
			{
				return null;
			}
			text.Write(buffer, 0, webSocketReceiveResult.Count);
			if (text.Length > 262144)
			{
				throw new InvalidOperationException("message too large for Twitch chat");
			}
		}
		while (!webSocketReceiveResult.EndOfMessage);
		return Encoding.UTF8.GetString(text.GetBuffer(), 0, (int)text.Length);
	}

	private async Task YouTubeLoopAsync(YouTubeTarget target, int generation, CancellationToken token)
	{
		int failures = 0;
		int notLive = 0;
		while (!token.IsCancellationRequested)
		{
			int num;
			try
			{
				bool flag = notLive >= 15;
				bool flag2 = await YouTubeSessionAsync(target, generation, flag ? Loc.T("not live right now, checking every few minutes") : "", token);
				failures = 0;
				notLive = ((!flag2) ? (notLive + 1) : 0);
				num = ((notLive > 15) ? 180 : 60);
			}
			catch (OperationCanceledException) when (token.IsCancellationRequested)
			{
				break;
			}
			catch (Exception ex2)
			{
				if (failures++ == 0)
				{
					Log.Write("YouTube chat: " + ex2.Message);
				}
				SetSource(_youTubeSlot, generation, (ChatSource s) => s with
				{
					Status = ChatStatus.Failed,
					Detail = Loc.T("YouTube cannot be reached.")
				});
				num = Math.Max(10, Backoff(failures));
			}
			try
			{
				await Task.Delay(TimeSpan.FromSeconds(num), token);
			}
			catch (OperationCanceledException)
			{
				break;
			}
		}
	}

	private async Task<bool> YouTubeSessionAsync(YouTubeTarget target, int generation, string notLiveDetail, CancellationToken token)
	{
		string videoId = target.VideoId;
		if (videoId == null)
		{
			string livePageUrl = target.LivePageUrl;
			string text = ((livePageUrl == null) ? null : (await LiveVideoIdAsync(livePageUrl, token)));
			videoId = text;
			if (videoId == null)
			{
				SetSource(_youTubeSlot, generation, (ChatSource s) => s with
				{
					Status = ChatStatus.NotLive,
					Detail = notLiveDetail
				});
				return false;
			}
		}
		YouTubeSession session = YouTubeChat.ParseChatPage(await _http.GetStringAsync(YouTubeChat.ChatPageUrl(videoId), token), DateTimeOffset.Now);
		if ((object)session == null)
		{
			SetSource(_youTubeSlot, generation, (ChatSource s) => s with
			{
				Status = ChatStatus.NotLive,
				Detail = Loc.T("This stream has no live chat.")
			});
			return false;
		}
		Log.Write("YouTube chat: following " + videoId);
		SetSource(_youTubeSlot, generation, (ChatSource s) => s with
		{
			Status = ChatStatus.Live,
			Detail = ""
		});
		foreach (ChatMessage message in session.Messages)
		{
			Add(_youTubeSlot, generation, message, live: false);
		}
		string continuation = session.Continuation;
		string url = "https://www.youtube.com/youtubei/v1/live_chat/get_live_chat?prettyPrint=false" + ((session.ApiKey.Length > 0) ? ("&key=" + Uri.EscapeDataString(session.ApiKey)) : "");
		while (!token.IsCancellationRequested)
		{
			using StringContent content = new StringContent(YouTubeChat.RequestBody(session.ClientVersion, continuation), Encoding.UTF8, "application/json");
			using HttpResponseMessage response = await _http.PostAsync(url, content, token);
			response.EnsureSuccessStatusCode();
			YouTubePoll youTubePoll = YouTubeChat.ParsePoll(await response.Content.ReadAsStringAsync(token), DateTimeOffset.Now);
			foreach (ChatMessage message2 in youTubePoll.Messages)
			{
				Add(_youTubeSlot, generation, message2, live: true);
			}
			if (youTubePoll.Deleted.Count > 0)
			{
				HashSet<string> gone = youTubePoll.Deleted.ToHashSet();
				Remove(_youTubeSlot, generation, (ChatMessage m) => m.Platform == ChatPlatform.YouTube && gone.Contains(m.Id));
			}
			if (youTubePoll.Continuation == null)
			{
				Log.Write("YouTube chat: the stream ended");
				SetSource(_youTubeSlot, generation, (ChatSource s) => s with
				{
					Status = ChatStatus.NotLive,
					Detail = ""
				});
				return true;
			}
			continuation = youTubePoll.Continuation;
			await Task.Delay(Math.Clamp(youTubePoll.TimeoutMs, 1000, 5000), token);
		}
		return true;
	}

	private async Task<string?> LiveVideoIdAsync(string url, CancellationToken token)
	{
		using HttpResponseMessage response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
		response.EnsureSuccessStatusCode();
		string result;
		await using (Stream stream = await response.Content.ReadAsStreamAsync(token))
		{
			using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
			char[] buffer = new char[16384];
			StringBuilder window = new StringBuilder();
			long read = 0L;
			while (true)
			{
				if (read < 4194304)
				{
					int num = await reader.ReadAsync(buffer.AsMemory(), token);
					if (num != 0)
					{
						read += num;
						if (window.Length > 512)
						{
							window.Remove(0, window.Length - 512);
						}
						window.Append(buffer, 0, num);
						string text = window.ToString();
						string text2 = YouTubeChat.LiveVideoId(text);
						if (text2 != null)
						{
							result = text2;
							break;
						}
						if (text.Contains("</head>", StringComparison.OrdinalIgnoreCase))
						{
							result = null;
							break;
						}
						continue;
					}
				}
				result = null;
				break;
			}
		}
		return result;
	}

	private void Add(Slot slot, int generation, ChatMessage message, bool live)
	{
		lock (_gate)
		{
			if (generation != slot.Generation)
			{
				return;
			}
			ChatLog chatLog = _log.Add(message, 200);
			if ((object)chatLog == _log)
			{
				return;
			}
			_log = chatLog;
		}
		RaiseChanged();
		if (!live)
		{
			return;
		}
		try
		{
			this.Received?.Invoke(message);
		}
		catch (Exception ex)
		{
			Log.Write("Chat message handler: " + ex.Message);
		}
	}

	private void Remove(Slot slot, int generation, Func<ChatMessage, bool> taken)
	{
		lock (_gate)
		{
			if (generation != slot.Generation)
			{
				return;
			}
			ChatLog chatLog = _log.Remove(taken);
			if ((object)chatLog == _log)
			{
				return;
			}
			_log = chatLog;
		}
		RaiseChanged();
	}

	private void SetSource(Slot slot, int generation, Func<ChatSource, ChatSource> change)
	{
		lock (_gate)
		{
			if (generation != slot.Generation)
			{
				return;
			}
			ChatSource chatSource = change(slot.Source);
			if (chatSource == slot.Source)
			{
				return;
			}
			slot.Source = chatSource;
		}
		RaiseChanged();
	}

	private void RaiseChanged()
	{
		try
		{
			this.Changed?.Invoke();
		}
		catch (Exception ex)
		{
			Log.Write("Chat change handler: " + ex.Message);
		}
	}

	public static string Describe(ChatSource source)
	{
		string text = ((source.Platform == ChatPlatform.Twitch) ? "Twitch" : "YouTube");
		return source.Status switch
		{
			ChatStatus.Invalid => (source.Platform == ChatPlatform.Twitch) ? Loc.T("\"{0}\" is not a Twitch channel name.", source.Channel) : Loc.T("\"{0}\" is not a YouTube channel or video link.", source.Channel), 
			ChatStatus.Connecting => Loc.T("{0}: connecting…", text), 
			ChatStatus.Live => Loc.T("{0}: connected", text), 
			ChatStatus.NotLive => (source.Detail.Length > 0) ? (text + ": " + source.Detail) : Loc.T("{0}: not live right now, checking every minute", text), 
			ChatStatus.Failed => text + ": " + source.Detail, 
			_ => "", 
		};
	}

	public void Dispose()
	{
		RunCts?[] array;
		lock (_gate)
		{
			if (_disposed)
			{
				return;
			}
			_disposed = true;
			array = new RunCts?[2] { _twitchSlot.Cts, _youTubeSlot.Cts };
			_twitchSlot.Cts = (_youTubeSlot.Cts = null);
			_twitchSlot.Generation++;
			_youTubeSlot.Generation++;
		}
		foreach (RunCts? obj in array)
		{
			obj?.CancelAndRelease();
		}
		ReleaseServiceRef();
	}
}
