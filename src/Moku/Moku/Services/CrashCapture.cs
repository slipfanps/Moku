using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Moku.Configuration;

namespace Moku.Services;

internal static class CrashCapture
{
	private struct EXCEPTION_RECORD
	{
		public uint ExceptionCode;

		public uint ExceptionFlags;

		public unsafe EXCEPTION_RECORD* Inner;

		public nint ExceptionAddress;

		public uint NumberParameters;

		public unsafe fixed ulong ExceptionInformation[15];
	}

	private struct EXCEPTION_POINTERS
	{
		public unsafe EXCEPTION_RECORD* ExceptionRecord;

		public nint ContextRecord;
	}

	[StructLayout(LayoutKind.Sequential, Pack = 4)]
	private struct MINIDUMP_EXCEPTION_INFORMATION
	{
		public uint ThreadId;

		public unsafe EXCEPTION_POINTERS* ExceptionPointers;

		public int ClientPointers;
	}

	private const int KeepDumps = 3;

	private const int EXCEPTION_CONTINUE_SEARCH = 0;

	private const uint GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS = 4u;

	private const uint GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT = 2u;

	private const uint DumpType = 4196u;

	private static nint _previous;

	private static int _entered;

	private static nint _writeDump;

	public static string Folder => Path.Combine(AppPaths.DataDirectory, "crashes");

	public unsafe static void Install()
	{
		try
		{
			if (NativeLibrary.TryLoad("dbghelp.dll", out var handle))
			{
				NativeLibrary.TryGetExport(handle, "MiniDumpWriteDump", out _writeDump);
			}
			_previous = SetUnhandledExceptionFilter((nint)(delegate* unmanaged<EXCEPTION_POINTERS*, int>)(&OnUnhandled));
		}
		catch (Exception ex)
		{
			Log.Write("Crash capture: not installed: " + ex.Message);
		}
	}

	[UnmanagedCallersOnly]
	private unsafe static int OnUnhandled(EXCEPTION_POINTERS* pointers)
	{
		if (Interlocked.Exchange(ref _entered, 1) == 0)
		{
			try
			{
				EXCEPTION_RECORD* exceptionRecord = pointers->ExceptionRecord;
				Log.Write($"Fatal (native): {Describe((int)exceptionRecord->ExceptionCode)} at {Where(exceptionRecord->ExceptionAddress)}, thread {GetCurrentThreadId()}");
				string text = WriteDump(pointers);
				Log.Write("Fatal (native): " + ((text == null) ? "no crash dump could be written" : ("crash dump " + text)));
			}
			catch
			{
			}
		}
		if (_previous == 0)
		{
			return 0;
		}
		return ((delegate* unmanaged<EXCEPTION_POINTERS*, int>)_previous)(pointers);
	}

	private unsafe static string Where(nint address)
	{
		if (GetModuleHandleExW(6u, address, out var module) && module != 0)
		{
			char* ptr = stackalloc char[260];
			uint moduleFileNameW = GetModuleFileNameW(module, ptr, 260u);
			string value = ((moduleFileNameW == 0) ? "?" : Path.GetFileName(new string(ptr, 0, (int)moduleFileNameW)));
			return $"{value}+0x{address - module:X}";
		}
		return $"0x{address:X}";
	}

	private unsafe static string? WriteDump(EXCEPTION_POINTERS* pointers)
	{
		if (_writeDump == 0)
		{
			return null;
		}
		try
		{
			Directory.CreateDirectory(Folder);
			foreach (FileInfo item in (from f in new DirectoryInfo(Folder).GetFiles("*.dmp")
				orderby f.CreationTimeUtc descending
				select f).Skip(2))
			{
				item.Delete();
			}
			string text = Path.Combine(Folder, $"Moku-{DateTime.Now:yyyyMMdd-HHmmss}.dmp");
			using FileStream fileStream = new FileStream(text, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
			MINIDUMP_EXCEPTION_INFORMATION mINIDUMP_EXCEPTION_INFORMATION = default(MINIDUMP_EXCEPTION_INFORMATION);
			mINIDUMP_EXCEPTION_INFORMATION.ThreadId = GetCurrentThreadId();
			mINIDUMP_EXCEPTION_INFORMATION.ExceptionPointers = pointers;
			mINIDUMP_EXCEPTION_INFORMATION.ClientPointers = 0;
			MINIDUMP_EXCEPTION_INFORMATION mINIDUMP_EXCEPTION_INFORMATION2 = mINIDUMP_EXCEPTION_INFORMATION;
			return (((delegate* unmanaged<nint, uint, nint, uint, MINIDUMP_EXCEPTION_INFORMATION*, nint, nint, int>)_writeDump)(GetCurrentProcess(), (uint)Environment.ProcessId, fileStream.SafeFileHandle.DangerousGetHandle(), 4196u, &mINIDUMP_EXCEPTION_INFORMATION2, 0, 0) != 0) ? text : null;
		}
		catch (Exception)
		{
			return null;
		}
	}

	public static void TestCrashIfAsked()
	{
		if (Environment.GetEnvironmentVariable("MOKU_TEST_NATIVE_CRASH") != "1")
		{
			return;
		}
		Log.Write("Crash capture: test crash in 10 s (MOKU_TEST_NATIVE_CRASH=1)");
		Task.Delay(TimeSpan.FromSeconds(10L)).ContinueWith(delegate
		{
			if (NativeLibrary.TryLoad("msvcrt.dll", out var handle) && NativeLibrary.TryGetExport(handle, "strlen", out var address))
			{
				CreateThread(0, 0u, address, 16, 0u, out var _);
			}
		}, TaskScheduler.Default);
	}

	public static string Describe(int code)
	{
		string text = $"0x{code:X8}";
		return text + " (" + (uint)code switch
		{
			0u => "a normal exit", 
			1u => "ended by another program (End task, or a kill with code 1)", 
			uint.MaxValue => "ended by another program (a kill with code -1, as PowerShell's Stop-Process does)", 
			3221225477u => "access violation: code read or wrote memory it may not", 
			3221226505u => "fail-fast: a Windows or .NET check stopped the process (also stack buffer overrun)", 
			3221226356u => "heap corruption", 
			3221225725u => "stack overflow", 
			3221226525u => "a fault inside a callback from Windows", 
			3221227010u => "fail-fast raised by a component", 
			3762504530u => "a .NET exception nobody caught", 
			2148734499u => ".NET fail-fast (Environment.FailFast)", 
			2148734214u => ".NET runtime internal error", 
			3221225786u => "Ctrl+C or the console closing", 
			1073807364u => "ended by Windows (log off or shut down)", 
			_ => "unknown", 
		} + ")";
	}

	[DllImport("kernel32.dll")]
	private static extern nint SetUnhandledExceptionFilter(nint filter);

	[DllImport("kernel32.dll")]
	private static extern nint CreateThread(nint attributes, nuint stackSize, nint start, nint parameter, uint flags, out uint threadId);

	[DllImport("kernel32.dll")]
	private static extern uint GetCurrentThreadId();

	[DllImport("kernel32.dll")]
	private static extern nint GetCurrentProcess();

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern bool GetModuleHandleExW(uint flags, nint address, out nint module);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private unsafe static extern uint GetModuleFileNameW(nint module, char* name, uint size);
}
