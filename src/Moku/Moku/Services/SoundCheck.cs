using System;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;

namespace Moku.Services;

internal sealed class SoundCheck : IDisposable
{
	private WasapiCapture? _capture;

	private MMDevice? _device;

	public bool Listening => _capture != null;

	public bool StartListening()
	{
		if (_capture != null)
		{
			return true;
		}
		try
		{
			using MMDeviceEnumerator mMDeviceEnumerator = new MMDeviceEnumerator();
			_device = mMDeviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
			_capture = new WasapiCapture(_device)
			{
				ShareMode = AudioClientShareMode.Shared
			};
			_capture.DataAvailable += delegate
			{
			};
			_capture.StartRecording();
			return true;
		}
		catch (Exception ex)
		{
			Log.Write("Mic test could not start: " + ex.Message);
			StopListening();
			return false;
		}
	}

	public void StopListening()
	{
		try
		{
			_capture?.StopRecording();
		}
		catch (Exception ex)
		{
			Log.Write("Mic test stop: " + ex.Message);
		}
		_capture?.Dispose();
		_capture = null;
		_device?.Dispose();
		_device = null;
	}

	public static void PlayChime()
	{
		Task.Run(delegate
		{
			try
			{
				string media = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");
				string text = new string[3] { "Windows Notify Calendar.wav", "Windows Notify System Generic.wav", "chimes.wav" }.Select((string name) => Path.Combine(media, name)).FirstOrDefault(File.Exists);
				if (text == null)
				{
					SystemSounds.Asterisk.Play();
					return;
				}
				using SoundPlayer soundPlayer = new SoundPlayer(text);
				soundPlayer.PlaySync();
			}
			catch (Exception ex)
			{
				Log.Write("Test sound: " + ex.Message);
			}
		});
	}

	public void Dispose()
	{
		StopListening();
	}
}
