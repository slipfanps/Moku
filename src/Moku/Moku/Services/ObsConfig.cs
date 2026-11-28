using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Moku.Localization;

namespace Moku.Services;

internal sealed record ObsConfig(bool Installed, bool ServerEnabled, int Port, bool AuthRequired, string Password)
{
	private static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "obs-studio");

	private static string File => Path.Combine(Folder, "plugin_config", "obs-websocket", "config.json");

	public static readonly ObsConfig NotInstalled = new ObsConfig(Installed: false, ServerEnabled: false, 4455, AuthRequired: false, "");

	public static ObsConfig Read()
	{
		try
		{
			if (!Directory.Exists(Folder))
			{
				return NotInstalled;
			}
			if (!System.IO.File.Exists(File))
			{
				return new ObsConfig(Installed: true, ServerEnabled: false, 4455, AuthRequired: false, "");
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(System.IO.File.ReadAllText(File));
			JsonElement root = jsonDocument.RootElement;
			JsonElement value;
			int value2;
			int port = ((root.TryGetProperty("server_port", out value) && value.TryGetInt32(out value2)) ? value2 : 4455);
			JsonElement value3;
			string password = ((root.TryGetProperty("server_password", out value3) && value3.ValueKind == JsonValueKind.String) ? (value3.GetString() ?? "") : "");
			return new ObsConfig(Installed: true, Bool("server_enabled"), port, Bool("auth_required"), password);
			bool Bool(string name)
			{
				if (root.TryGetProperty(name, out var value4))
				{
					return value4.ValueKind == JsonValueKind.True;
				}
				return false;
			}
		}
		catch (Exception ex)
		{
			Log.Write("OBS settings unreadable: " + ex.Message);
			return new ObsConfig(Installed: true, ServerEnabled: false, 4455, AuthRequired: false, "");
		}
	}

	public string Describe()
	{
		if (Installed)
		{
			if (ServerEnabled)
			{
				return Loc.T("Found OBS on this PC: port {0}, password read from OBS. Nothing to set up.", Port);
			}
			return Loc.T("In OBS, open Tools > WebSocket Server Settings and tick Enable WebSocket server. Nothing else is needed.");
		}
		return Loc.T("OBS Studio is not installed on this PC.");
	}

	[CompilerGenerated]
	private ObsConfig(ObsConfig original)
	{
		Installed = original.Installed;
		ServerEnabled = original.ServerEnabled;
		Port = original.Port;
		AuthRequired = original.AuthRequired;
		Password = original.Password;
	}
}
