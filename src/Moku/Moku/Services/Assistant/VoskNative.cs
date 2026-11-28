using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Moku.Services.Assistant;

/// <summary>
/// A thin libvosk binding. The Vosk NuGet wrapper marshals the grammar as an ANSI string, which turns
/// every Cyrillic word into «?» and leaves only [unk]; here the grammar goes in as UTF-8 bytes. The
/// native library itself still comes from the Vosk package.
/// </summary>
internal static class VoskNative
{
	[DllImport("libvosk", CallingConvention = CallingConvention.Cdecl)]
	public static extern void vosk_set_log_level(int level);

	[DllImport("libvosk", CallingConvention = CallingConvention.Cdecl)]
	public static extern IntPtr vosk_model_new([MarshalAs(UnmanagedType.LPStr)] string path);

	[DllImport("libvosk", CallingConvention = CallingConvention.Cdecl)]
	public static extern void vosk_model_free(IntPtr model);

	[DllImport("libvosk", CallingConvention = CallingConvention.Cdecl)]
	public static extern IntPtr vosk_recognizer_new_grm(IntPtr model, float sampleRate, byte[] grammar);

	[DllImport("libvosk", CallingConvention = CallingConvention.Cdecl)]
	public static extern int vosk_recognizer_accept_waveform_s(IntPtr recognizer, short[] data, int length);

	[DllImport("libvosk", CallingConvention = CallingConvention.Cdecl)]
	public static extern IntPtr vosk_recognizer_result(IntPtr recognizer);

	[DllImport("libvosk", CallingConvention = CallingConvention.Cdecl)]
	public static extern IntPtr vosk_recognizer_partial_result(IntPtr recognizer);

	[DllImport("libvosk", CallingConvention = CallingConvention.Cdecl)]
	public static extern IntPtr vosk_recognizer_final_result(IntPtr recognizer);

	[DllImport("libvosk", CallingConvention = CallingConvention.Cdecl)]
	public static extern void vosk_recognizer_free(IntPtr recognizer);
}

internal sealed class VoskModel : IDisposable
{
	public IntPtr Handle { get; private set; }

	public VoskModel(string path)
	{
		VoskNative.vosk_set_log_level(-1);
		Handle = VoskNative.vosk_model_new(path);
		if (Handle == IntPtr.Zero)
		{
			throw new InvalidOperationException("Vosk could not load the model in " + path);
		}
	}

	public void Dispose()
	{
		if (Handle != IntPtr.Zero)
		{
			VoskNative.vosk_model_free(Handle);
			Handle = IntPtr.Zero;
		}
	}
}

/// <summary>A Vosk recogniser limited to a grammar (a JSON array of words or phrases, with "[unk]").</summary>
internal sealed class VoskGrammar : IDisposable
{
	private IntPtr _handle;

	public VoskGrammar(VoskModel model, float sampleRate, string grammarJson)
	{
		_handle = VoskNative.vosk_recognizer_new_grm(model.Handle, sampleRate, Encoding.UTF8.GetBytes(grammarJson + "\0"));
		if (_handle == IntPtr.Zero)
		{
			throw new InvalidOperationException("Vosk could not build the command grammar");
		}
	}

	/// <summary>True when Vosk heard the end of an utterance; its text is then in <see cref="Result"/>.</summary>
	public bool AcceptWaveform(short[] samples, int length)
	{
		return VoskNative.vosk_recognizer_accept_waveform_s(_handle, samples, length) != 0;
	}

	public string Result()
	{
		return Marshal.PtrToStringUTF8(VoskNative.vosk_recognizer_result(_handle)) ?? "";
	}

	public string PartialResult()
	{
		return Marshal.PtrToStringUTF8(VoskNative.vosk_recognizer_partial_result(_handle)) ?? "";
	}

	public string FinalResult()
	{
		return Marshal.PtrToStringUTF8(VoskNative.vosk_recognizer_final_result(_handle)) ?? "";
	}

	public void Dispose()
	{
		if (_handle != IntPtr.Zero)
		{
			VoskNative.vosk_recognizer_free(_handle);
			_handle = IntPtr.Zero;
		}
	}
}
