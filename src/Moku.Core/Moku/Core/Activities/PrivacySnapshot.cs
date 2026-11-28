namespace Moku.Core.Activities;

public readonly record struct PrivacySnapshot(bool Microphone, bool Camera, bool Screen)
{
	public bool Any
	{
		get
		{
			if (!Microphone && !Camera)
			{
				return Screen;
			}
			return true;
		}
	}

	public string Label
	{
		get
		{
			PrivacySnapshot privacySnapshot = this;
			if (!privacySnapshot.Screen)
			{
				if (privacySnapshot.Camera)
				{
					if (privacySnapshot.Microphone)
					{
						return "Camera and mic";
					}
					return "Camera on";
				}
				if (privacySnapshot.Microphone)
				{
					return "Mic on";
				}
				return "";
			}
			return "Sharing screen";
		}
	}

	public static readonly PrivacySnapshot Empty = new PrivacySnapshot(Microphone: false, Camera: false, Screen: false);
}
