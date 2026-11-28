using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Widgets;

public static class IdleFace
{
	public const double MusicRestsAfterSeconds = 2.0;

	public static readonly IReadOnlyList<(IdleFaceKind Kind, string Key)> Faces = new _003C_003Ez__ReadOnlyArray<(IdleFaceKind, string)>(new(IdleFaceKind, string)[9]
	{
		(IdleFaceKind.Empty, "empty"),
		(IdleFaceKind.Time, "time"),
		(IdleFaceKind.Date, "date"),
		(IdleFaceKind.Weather, "weather"),
		(IdleFaceKind.TimeWeather, "timeweather"),
		(IdleFaceKind.Battery, "battery"),
		(IdleFaceKind.Computer, "computer"),
		(IdleFaceKind.NextEvent, "event"),
		(IdleFaceKind.Pet, "pet")
	});

	public static readonly IReadOnlyList<(PetKind Kind, string Key)> Pets = new _003C_003Ez__ReadOnlyArray<(PetKind, string)>(new(PetKind, string)[3]
	{
		(PetKind.Cat, "cat"),
		(PetKind.Dog, "dog"),
		(PetKind.Bunny, "bunny")
	});

	public const string EmptyKey = "empty";

	public const string CatKey = "cat";

	public static IdleFaceKind Parse(string? key)
	{
		string text = key?.Trim().ToLowerInvariant();
		foreach (var face in Faces)
		{
			var (result, _) = face;
			if (face.Key == text)
			{
				return result;
			}
		}
		return IdleFaceKind.Empty;
	}

	public static string KeyOf(IdleFaceKind kind)
	{
		return Faces.First<(IdleFaceKind, string)>(((IdleFaceKind Kind, string Key) f) => f.Kind == kind).Item2;
	}

	public static PetKind ParsePet(string? key)
	{
		string text = key?.Trim().ToLowerInvariant();
		foreach (var pet in Pets)
		{
			var (result, _) = pet;
			if (pet.Key == text)
			{
				return result;
			}
		}
		return PetKind.Cat;
	}

	public static string KeyOf(PetKind kind)
	{
		return Pets.First<(PetKind, string)>(((PetKind Kind, string Key) p) => p.Kind == kind).Item2;
	}

	public static float Width(IdleFaceKind kind, float plain)
	{
		return Math.Max(plain, kind switch
		{
			IdleFaceKind.TimeWeather => 176f, 
			IdleFaceKind.Computer => 172f, 
			IdleFaceKind.NextEvent => 236f, 
			IdleFaceKind.Pet => 172f, 
			_ => plain, 
		});
	}

	public static bool MusicRests(IdleFaceKind face, bool hasSession, bool playing, double pausedSeconds)
	{
		if (face != IdleFaceKind.Empty && hasSession && !playing)
		{
			return pausedSeconds >= 2.0;
		}
		return false;
	}

	public static bool NeedsWeather(IdleFaceKind kind)
	{
		if ((uint)(kind - 3) <= 1u)
		{
			return true;
		}
		return false;
	}

	public static bool NeedsStats(IdleFaceKind kind)
	{
		return kind == IdleFaceKind.Computer;
	}
}
