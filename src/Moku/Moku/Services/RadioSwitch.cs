using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.Devices.Radios;

namespace Moku.Services;

internal sealed class RadioSwitch(RadioKind kind) : IDisposable
{
	private Radio? _radio;

	public bool IsAvailable { get; private set; }

	public bool IsOn { get; private set; }

	public event Action? Changed;

	public void Start()
	{
		Task.Run(async delegate
		{
			_ = 1;
			try
			{
				if (await Radio.RequestAccessAsync() == RadioAccessStatus.Allowed)
				{
					_radio = (await Radio.GetRadiosAsync()).FirstOrDefault((Radio r) => r.Kind == kind);
					if ((object)_radio != null)
					{
						IsOn = _radio.State == RadioState.On;
						IsAvailable = true;
						_radio.StateChanged += delegate(Radio r, object _)
						{
							IsOn = r.State == RadioState.On;
							this.Changed?.Invoke();
						};
						this.Changed?.Invoke();
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write($"{kind} radio unavailable: " + ex.Message);
			}
		});
	}

	public void Toggle()
	{
		Radio radio = _radio;
		if ((object)radio == null)
		{
			return;
		}
		RadioState target = ((!IsOn) ? RadioState.On : RadioState.Off);
		Task.Run(async delegate
		{
			try
			{
				RadioAccessStatus radioAccessStatus = await radio.SetStateAsync(target);
				if (radioAccessStatus != RadioAccessStatus.Allowed)
				{
					Log.Write($"{kind} radio switch refused: " + radioAccessStatus);
				}
			}
			catch (Exception ex)
			{
				Log.Write($"{kind} radio switch failed: " + ex.Message);
			}
		});
	}

	public void Dispose()
	{
		_radio = null;
	}
}
