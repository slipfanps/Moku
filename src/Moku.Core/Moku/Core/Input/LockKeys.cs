namespace Moku.Core.Input;

public static class LockKeys
{
	public static LockChange? Changed(LockState? before, LockState now)
	{
		if (before.HasValue)
		{
			LockState valueOrDefault = before.GetValueOrDefault();
			if (valueOrDefault.CapsLock != now.CapsLock)
			{
				return new LockChange(LockKey.CapsLock, now.CapsLock);
			}
			if (valueOrDefault.NumLock != now.NumLock)
			{
				return new LockChange(LockKey.NumLock, now.NumLock);
			}
			if (valueOrDefault.ScrollLock != now.ScrollLock)
			{
				return new LockChange(LockKey.ScrollLock, now.ScrollLock);
			}
			return null;
		}
		return null;
	}
}
