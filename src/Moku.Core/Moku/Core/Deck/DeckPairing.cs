using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Moku.Core.Deck;

public sealed class DeckPairing(Func<DateTimeOffset> clock, IEnumerable<DeckDevice>? devices = null)
{
	private sealed record Ticket(string Id, DeckPendingPhone Phone, DateTimeOffset Asked, bool? Allowed = null);

	public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(2L);

	public static readonly TimeSpan AnswerLifetime = TimeSpan.FromMinutes(2L);

	private const int SecretBytes = 32;

	private const int TypedCodeRange = 1000000;

	private readonly object _gate = new object();

	private IReadOnlyList<DeckDevice> _devices = [.. devices ?? []];

	private string? _code;

	private string? _typedCode;

	private DateTimeOffset _codeExpires;

	private Ticket? _ticket;

	public IReadOnlyList<DeckDevice> Devices
	{
		get
		{
			lock (_gate)
			{
				return _devices;
			}
		}
	}

	public bool CodeActive
	{
		get
		{
			lock (_gate)
			{
				return _code != null && clock() < _codeExpires;
			}
		}
	}

	public string? TypedCode
	{
		get
		{
			lock (_gate)
			{
				return (_code != null && clock() < _codeExpires) ? _typedCode : null;
			}
		}
	}

	public DeckPendingPhone? Pending
	{
		get
		{
			lock (_gate)
			{
				Ticket ticket = _ticket;
				return ((object)ticket != null && !ticket.Allowed.HasValue && clock() - ticket.Asked < AnswerLifetime) ? ticket.Phone : null;
			}
		}
	}

	public event Action? Changed;

	public string NewCode()
	{
		string text = NewSecret();
		lock (_gate)
		{
			_code = text;
			_typedCode = RandomNumberGenerator.GetInt32(1000000).ToString("D6", CultureInfo.InvariantCulture);
			_codeExpires = clock() + CodeLifetime;
		}
		this.Changed?.Invoke();
		return text;
	}

	public void EndCode()
	{
		lock (_gate)
		{
			_code = null;
			_typedCode = null;
			Ticket ticket = _ticket;
			if ((object)ticket != null && !ticket.Allowed.HasValue)
			{
				_ticket = _ticket with
				{
					Allowed = false
				};
			}
		}
		this.Changed?.Invoke();
	}

	public string? Claim(string code, string name, string address)
	{
		string text;
		lock (_gate)
		{
			string code2 = _code;
			if (code2 == null)
			{
				goto IL_003f;
			}
			string typedCode = _typedCode;
			if (typedCode == null || clock() >= _codeExpires)
			{
				goto IL_003f;
			}
			if (!(SameText(code, code2) | SameText(code, typedCode)))
			{
				return null;
			}
			_code = null;
			_typedCode = null;
			text = NewSecret();
			_ticket = new Ticket(text, new DeckPendingPhone(name, address), clock(), null);
			goto end_IL_0009;
			IL_003f:
			return null;
			end_IL_0009:;
		}
		this.Changed?.Invoke();
		return text;
	}

	public void Answer(bool allow)
	{
		lock (_gate)
		{
			Ticket ticket = _ticket;
			if ((object)ticket == null || ticket.Allowed.HasValue)
			{
				return;
			}
			_ticket = ticket with
			{
				Allowed = allow
			};
		}
		this.Changed?.Invoke();
	}

	public DeckPoll Poll(string ticketId)
	{
		DeckPoll result;
		lock (_gate)
		{
			Ticket ticket = _ticket;
			if ((object)ticket == null || !SameText(ticketId, ticket.Id))
			{
				return new DeckPoll(DeckPollState.Expired);
			}
			if (!ticket.Allowed.HasValue && clock() - ticket.Asked >= AnswerLifetime)
			{
				_ticket = null;
				return new DeckPoll(DeckPollState.Expired);
			}
			if (!ticket.Allowed.HasValue)
			{
				return new DeckPoll(DeckPollState.Waiting);
			}
			_ticket = null;
			if (ticket.Allowed == false)
			{
				return new DeckPoll(DeckPollState.Refused);
			}
			string token = NewSecret();
			DeckDevice deckDevice = new DeckDevice(NewSecret().Substring(0, 12), ticket.Phone.Name, Hash(token), clock(), clock());
			IReadOnlyList<DeckDevice> devices = _devices;
			int num = 0;
			DeckDevice[] array = new DeckDevice[1 + devices.Count];
			foreach (DeckDevice item in devices)
			{
				array[num] = item;
				num++;
			}
			array[num] = deckDevice;
			_devices = new _003C_003Ez__ReadOnlyArray<DeckDevice>(array);
			result = new DeckPoll(DeckPollState.Approved, token);
		}
		this.Changed?.Invoke();
		return result;
	}

	public DeckDevice? Authorize(string? token)
	{
		if (string.IsNullOrEmpty(token))
		{
			return null;
		}
		Span<byte> utf8 = (token.Length <= 128) ? stackalloc byte[384] : new byte[Encoding.UTF8.GetMaxByteCount(token.Length)];
		int written = Encoding.UTF8.GetBytes(token.AsSpan(), utf8);
		Span<byte> digest = stackalloc byte[32];
		SHA256.HashData(utf8.Slice(0, written), digest);
		Span<char> hex = stackalloc char[64];
		Convert.TryToHexString(digest, hex, out _);
		ReadOnlySpan<byte> hexBytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes((ReadOnlySpan<char>)hex);
		lock (_gate)
		{
			DeckDevice? found = null;
			foreach (DeckDevice device in _devices)
			{
				if (CryptographicOperations.FixedTimeEquals(hexBytes, System.Runtime.InteropServices.MemoryMarshal.AsBytes(device.TokenHash.AsSpan())))
				{
					found = device;
				}
			}
			if ((object)found == null)
			{
				return null;
			}
			DateTimeOffset now = clock();
			if (now - found.LastSeen < TimeSpan.FromSeconds(5))
			{
				return found;
			}
			DeckDevice seen = found with
			{
				LastSeen = now
			};
			DeckDevice[] updated = new DeckDevice[_devices.Count];
			for (int i = 0; i < _devices.Count; i++)
			{
				DeckDevice d = _devices[i];
				updated[i] = ((object)d != found) ? d : seen;
			}
			_devices = new _003C_003Ez__ReadOnlyArray<DeckDevice>(updated);
			return seen;
		}
	}

	public void Remove(string id)
	{
		lock (_gate)
		{
			List<DeckDevice> list = new List<DeckDevice>();
			list.AddRange(_devices.Where((DeckDevice d) => d.Id != id));
			_devices = new _003C_003Ez__ReadOnlyList<DeckDevice>(list);
		}
		this.Changed?.Invoke();
	}

	private static string NewSecret()
	{
		return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).Replace('+', '-').Replace('/', '_')
			.TrimEnd('=');
	}

	private static string Hash(string token)
	{
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
	}

	private static bool SameText(string a, string b)
	{
		return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
	}
}
