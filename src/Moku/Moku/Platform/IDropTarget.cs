using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace Moku.Platform;

[ComImport]
[Guid("00000122-0000-0000-C000-000000000046")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDropTarget
{
	[PreserveSig]
	int DragEnter(IDataObject dataObject, uint keyState, POINTL point, ref uint effect);

	[PreserveSig]
	int DragOver(uint keyState, POINTL point, ref uint effect);

	[PreserveSig]
	int DragLeave();

	[PreserveSig]
	int Drop(IDataObject dataObject, uint keyState, POINTL point, ref uint effect);
}
