using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using Moku.Core.Rules;
using Moku.Platform;

namespace Moku.Services;

internal sealed class HotkeyService : IDisposable
{
	[CompilerGenerated]
	private sealed class _003CCandidates_003Ed__15 : IEnumerable<string>, IEnumerable, IEnumerator<string>, IEnumerator, IDisposable
	{
		private int _003C_003E1__state;

		private string _003C_003E2__current;

		private int _003C_003El__initialThreadId;

		private string gesture;

		public string _003C_003E3__gesture;

		private string _003Ckey_003E5__2;

		private List<string> _003Cmodifiers_003E5__3;

		string IEnumerator<string>.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		object IEnumerator.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		[DebuggerHidden]
		public _003CCandidates_003Ed__15(int _003C_003E1__state)
		{
			this._003C_003E1__state = _003C_003E1__state;
			_003C_003El__initialThreadId = Environment.CurrentManagedThreadId;
		}

		[DebuggerHidden]
		void IDisposable.Dispose()
		{
			_003Ckey_003E5__2 = null;
			_003Cmodifiers_003E5__3 = null;
			_003C_003E1__state = -2;
		}

		private bool MoveNext()
		{
			switch (_003C_003E1__state)
			{
			default:
				return false;
			case 0:
				_003C_003E1__state = -1;
				_003C_003E2__current = gesture;
				_003C_003E1__state = 1;
				return true;
			case 1:
			{
				_003C_003E1__state = -1;
				string[] array = gesture.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
				if (array.Length < 2)
				{
					return false;
				}
				_003Ckey_003E5__2 = array[^1];
				_003Cmodifiers_003E5__3 = array[..^1].ToList();
				if (!_003Cmodifiers_003E5__3.Contains<string>("Shift", StringComparer.OrdinalIgnoreCase))
				{
					_003C_003E2__current = string.Join("+", _003Cmodifiers_003E5__3.Append("Shift").Append(_003Ckey_003E5__2));
					_003C_003E1__state = 2;
					return true;
				}
				goto IL_00d5;
			}
			case 2:
				_003C_003E1__state = -1;
				goto IL_00d5;
			case 3:
				{
					_003C_003E1__state = -1;
					break;
				}
				IL_00d5:
				if (!_003Cmodifiers_003E5__3.Contains<string>("Win", StringComparer.OrdinalIgnoreCase))
				{
					_003C_003E2__current = string.Join("+", new string[1] { "Win" }.Concat(_003Cmodifiers_003E5__3).Append(_003Ckey_003E5__2));
					_003C_003E1__state = 3;
					return true;
				}
				break;
			}
			return false;
		}

		bool IEnumerator.MoveNext()
		{
			//ILSpy generated this explicit interface implementation from .override directive in MoveNext
			return this.MoveNext();
		}

		[DebuggerHidden]
		void IEnumerator.Reset()
		{
			throw new NotSupportedException();
		}

		[DebuggerHidden]
		IEnumerator<string> IEnumerable<string>.GetEnumerator()
		{
			_003CCandidates_003Ed__15 _003CCandidates_003Ed__;
			if (_003C_003E1__state == -2 && _003C_003El__initialThreadId == Environment.CurrentManagedThreadId)
			{
				_003C_003E1__state = 0;
				_003CCandidates_003Ed__ = this;
			}
			else
			{
				_003CCandidates_003Ed__ = new _003CCandidates_003Ed__15(0);
			}
			_003CCandidates_003Ed__.gesture = _003C_003E3__gesture;
			return _003CCandidates_003Ed__;
		}

		[DebuggerHidden]
		IEnumerator IEnumerable.GetEnumerator()
		{
			return ((IEnumerable<string>)this).GetEnumerator();
		}
	}

	private readonly Dictionary<int, string> _actions = new Dictionary<int, string>();

	private nint _window;

	public const string DeleteHovered = "delete-hovered";

	private const int DeleteKeyId = 48896;

	private const uint VkDelete = 46u;

	private bool _deleteWanted;

	private readonly Dictionary<string, string> _substituted = new Dictionary<string, string>();

	public IReadOnlyDictionary<string, string> Substituted => _substituted;

	public event Action<string>? Triggered;

	public void Attach(OverlayWindow window)
	{
		_window = window.Handle;
		window.Hotkey += delegate(int id)
		{
			string value;
			if (id == 48896)
			{
				this.Triggered?.Invoke("delete-hovered");
			}
			else if (id == CancelKeyId)
			{
				this.Triggered?.Invoke(AssistantCancel);
			}
			else if (_actions.TryGetValue(id, out value))
			{
				this.Triggered?.Invoke(value);
			}
		};
	}

	public void ArmDelete(bool on)
	{
		if (on != _deleteWanted && _window != 0)
		{
			_deleteWanted = on;
			if (on)
			{
				Win32.RegisterHotKey(_window, 48896, 16384u, 46u);
			}
			else
			{
				Win32.UnregisterHotKey(_window, 48896);
			}
		}
	}

	public const string AssistantCancel = "assistant-cancel";

	private const int CancelKeyId = 48897;

	private bool _cancelWanted;

	/// <summary>
	/// Esc cancels Moku. A registered hotkey is global and swallows the key in every app, so the app arms it
	/// only while Moku is up and the pointer is over the island.
	/// </summary>
	public void ArmCancel(bool on)
	{
		if (on != _cancelWanted && _window != 0)
		{
			_cancelWanted = on;
			if (on)
			{
				Win32.RegisterHotKey(_window, CancelKeyId, 16384u, 27u);
			}
			else
			{
				Win32.UnregisterHotKey(_window, CancelKeyId);
			}
		}
	}

	public IReadOnlyList<string> Apply(IEnumerable<HotkeyBinding> bindings)
	{
		UnregisterAll();
		_substituted.Clear();
		List<string> list = new List<string>();
		int id = 1;
		HotkeyGesture gesture;
		List<HotkeyBinding> list2 = bindings.Where((HotkeyBinding b) => HotkeyGesture.TryParse(b.Gesture, out gesture)).ToList();
		HashSet<(uint, uint)> hashSet = list2.Select(delegate(HotkeyBinding b)
		{
			HotkeyGesture.TryParse(b.Gesture, out var gesture2);
			return (Modifiers: gesture2.Modifiers, VirtualKey: gesture2.VirtualKey);
		}).ToHashSet();
		foreach (HotkeyBinding item in list2)
		{
			bool flag = false;
			foreach (string item2 in Candidates(item.Gesture))
			{
				if (HotkeyGesture.TryParse(item2, out var gesture3) && (!(item2 != item.Gesture) || !hashSet.Contains((gesture3.Modifiers, gesture3.VirtualKey))) && Win32.RegisterHotKey(_window, id, gesture3.Modifiers | 0x4000, gesture3.VirtualKey))
				{
					_actions[id++] = item.Action;
					flag = true;
					if (item2 != item.Gesture)
					{
						_substituted[item.Action] = item2;
						Log.Write($"Hotkey {item.Gesture} is taken by another app; {item.Action} is on {item2} instead.");
					}
					break;
				}
			}
			if (!flag)
			{
				list.Add(item.Gesture);
				Log.Write($"Hotkey {item.Gesture} is taken by another app; {item.Action} has no shortcut.");
			}
		}
		return list;
	}

	[IteratorStateMachine(typeof(_003CCandidates_003Ed__15))]
	private static IEnumerable<string> Candidates(string gesture)
	{
		//yield-return decompiler failed: Unexpected instruction in Iterator.Dispose()
		return new _003CCandidates_003Ed__15(-2)
		{
			_003C_003E3__gesture = gesture
		};
	}

	private void UnregisterAll()
	{
		foreach (int key in _actions.Keys)
		{
			Win32.UnregisterHotKey(_window, key);
		}
		_actions.Clear();
	}

	public void Dispose()
	{
		ArmDelete(on: false);
		ArmCancel(on: false);
		UnregisterAll();
	}
}
