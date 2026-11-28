using System;
using System.IO;
using System.Linq;
using System.Text;
using Moku.Services;
using Xunit;

namespace Moku.Tests;

/// <summary>The reminder and focus timer sounds: every tone offered plays a file that is there.</summary>
public class AlertToneTests
{
	[Fact]
	public void EveryListedTone_ResolvesToAFileThatExists()
	{
		var tones = Alarm.Tones();
		Assert.True(tones.Count >= Alarm.BuiltIn.Count);
		foreach (AlertTone tone in tones)
		{
			string path = Alarm.PathOf(tone);
			Assert.True(File.Exists(path), $"{tone.Key}: {path} is missing");
			Assert.Equal(path, Alarm.Resolve(tone.Key, Alarm.DefaultReminderTone));
		}
	}

	[Fact]
	public void BuiltInTones_AreShortPcmWavsInTheRepoAndTheOutput()
	{
		string repoSounds = Path.Combine(RepoRoot(), "assets", "Sounds");
		foreach (AlertTone tone in Alarm.BuiltIn)
		{
			Assert.False(tone.FromWindows);
			Assert.True(File.Exists(Path.Combine(repoSounds, tone.File)), $"assets/Sounds/{tone.File} is missing");
			// SoundPlayer plays only PCM WAV: 16-bit, 44.1 or 48 kHz, and an alert stays under 1.5 s.
			byte[] b = File.ReadAllBytes(Alarm.PathOf(tone));
			Assert.Equal("RIFF", Encoding.ASCII.GetString(b, 0, 4));
			Assert.Equal("WAVE", Encoding.ASCII.GetString(b, 8, 4));
			Assert.Equal("fmt ", Encoding.ASCII.GetString(b, 12, 4));
			Assert.Equal(1, BitConverter.ToUInt16(b, 20));
			int channels = BitConverter.ToUInt16(b, 22);
			int rate = BitConverter.ToInt32(b, 24);
			Assert.Equal(16, BitConverter.ToUInt16(b, 34));
			Assert.Contains(rate, new[] { 44100, 48000 });
			double seconds = (double)(b.Length - 44) / (rate * channels * 2);
			Assert.InRange(seconds, 0.05, 1.5);
		}
	}

	[Fact]
	public void Keys_AreUniqueAndDefaultsAreBuiltIn()
	{
		var keys = Alarm.BuiltIn.Concat(Alarm.WindowsTones).Select(t => t.Key).ToList();
		Assert.Equal(keys.Count, keys.Distinct(StringComparer.OrdinalIgnoreCase).Count());
		Assert.DoesNotContain(Alarm.NoTone, keys);
		Assert.Contains(Alarm.BuiltIn, t => t.Key == Alarm.DefaultReminderTone);
		Assert.Contains(Alarm.BuiltIn, t => t.Key == Alarm.DefaultTimerTone);
		Assert.Equal(Alarm.DefaultReminderTone, new Settings().ReminderTone);
		Assert.Equal(Alarm.DefaultTimerTone, new Settings().TimerTone);
	}

	[Fact]
	public void WindowsTones_AreOfferedOnlyWhenTheFileIsThere()
	{
		var offered = Alarm.Tones().Where(t => t.FromWindows).ToList();
		foreach (AlertTone tone in Alarm.WindowsTones)
		{
			Assert.Equal(File.Exists(Alarm.PathOf(tone)), offered.Contains(tone));
		}
	}

	[Fact]
	public void UnknownOrEmptyKey_FallsBackToTheDefault()
	{
		string chime = Alarm.PathOf(Alarm.BuiltIn.First(t => t.Key == Alarm.DefaultReminderTone));
		Assert.Equal(chime, Alarm.Resolve("no-such-tone", Alarm.DefaultReminderTone));
		Assert.Equal(chime, Alarm.Resolve("", Alarm.DefaultReminderTone));
		Assert.Equal(chime, Alarm.Resolve(null, Alarm.DefaultReminderTone));
		Assert.Equal(Alarm.PathOf(Alarm.BuiltIn.First(t => t.Key == "glass")), Alarm.Resolve(" GLASS ", Alarm.DefaultReminderTone));
	}

	private static string RepoRoot()
	{
		for (DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
		{
			if (File.Exists(Path.Combine(dir.FullName, "Moku.sln")))
			{
				return dir.FullName;
			}
		}
		throw new InvalidOperationException("Moku.sln not found above " + AppContext.BaseDirectory);
	}
}
