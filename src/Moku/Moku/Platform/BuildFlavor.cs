namespace Moku.Platform;

internal static class BuildFlavor
{
#if STORE
	public static readonly bool IsStore = true;
#else
	public static readonly bool IsStore = false;
#endif

#if STORE || PUBLISH
	public static readonly bool IsBeta = false;
#else
	public static readonly bool IsBeta = true;
#endif
}
