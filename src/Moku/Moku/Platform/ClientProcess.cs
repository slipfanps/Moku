using System;
using System.Collections.Generic;
using System.Net;
using System.Runtime.InteropServices;

namespace Moku.Platform;

internal static class ClientProcess
{
	private const int AF_INET = 2;

	private const int TCP_TABLE_OWNER_PID_CONNECTIONS = 4;

	private static readonly HashSet<string> Helpers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"curl.exe", "bash.exe", "sh.exe", "dash.exe", "zsh.exe", "cmd.exe", "powershell.exe", "pwsh.exe", "conhost.exe", "env.exe",
		"wsl.exe"
	};

	[DllImport("iphlpapi.dll", SetLastError = true)]
	private static extern uint GetExtendedTcpTable(nint table, ref int size, bool order, int family, int tableClass, uint reserved);

	public static int? Owner(IPEndPoint? client, int serverPort)
	{
		if (client == null || !IPAddress.IsLoopback(client.Address))
		{
			return null;
		}
		try
		{
			return OwnerOf(client.Port, serverPort);
		}
		catch (Exception ex)
		{
			Log.Write("Agent process: " + ex.Message);
			return null;
		}
	}

	public static int? AgentFrom(int owner)
	{
		try
		{
			return FirstNonHelperAncestor(owner);
		}
		catch (Exception ex)
		{
			Log.Write("Agent process: " + ex.Message);
			return null;
		}
	}

	private static int? OwnerOf(int clientPort, int serverPort)
	{
		int size = 0;
		GetExtendedTcpTable(0, ref size, order: false, 2, 4, 0u);
		nint num = Marshal.AllocHGlobal(size);
		try
		{
			if (GetExtendedTcpTable(num, ref size, order: false, 2, 4, 0u) != 0)
			{
				return null;
			}
			int num2 = Marshal.ReadInt32(num);
			for (int i = 0; i < num2; i++)
			{
				nint num3 = num + 4 + i * 24;
				int num4 = Port(Marshal.ReadInt32(num3 + 8));
				int num5 = Port(Marshal.ReadInt32(num3 + 16));
				if (num4 == clientPort && num5 == serverPort)
				{
					return Marshal.ReadInt32(num3 + 20);
				}
			}
			return null;
		}
		finally
		{
			Marshal.FreeHGlobal(num);
		}
	}

	private static int Port(int raw)
	{
		return ((raw & 0xFF) << 8) | ((raw >> 8) & 0xFF);
	}

	private static int? FirstNonHelperAncestor(int pid)
	{
		Dictionary<int, (int, string)> dictionary = ProcessTree.Snapshot();
		int num = pid;
		for (int i = 0; i < 10; i++)
		{
			if (!dictionary.TryGetValue(num, out var value))
			{
				return null;
			}
			if (!Helpers.Contains(value.Item2))
			{
				return num;
			}
			if (value.Item1 == num || value.Item1 <= 4)
			{
				return null;
			}
			num = value.Item1;
		}
		return null;
	}
}
