using System;
using NAudio.CoreAudioApi;

namespace Moku.Services;

internal static class AudioSessions
{
	public static void Release(AudioSessionControl session, string what)
	{
		try
		{
			session.Dispose();
		}
		catch (Exception ex)
		{
			Log.Write(what + ": " + ex.Message);
		}
		finally
		{
			GC.SuppressFinalize(session);
		}
	}
}
