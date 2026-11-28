using System;

namespace Moku.Scene;

public readonly record struct PhoneShareState(bool Active, string Url, bool[][] Modules, int Downloads, int Uploads, string Status = "", bool Receiving = false, bool ClipboardOnPhone = false)
{
	public static readonly PhoneShareState Off = new PhoneShareState(Active: false, "", Array.Empty<bool[]>(), 0, 0);
}
