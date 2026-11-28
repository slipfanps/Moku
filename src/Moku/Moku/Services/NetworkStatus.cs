using System;
using System.Threading;
using Windows.Networking.Connectivity;

namespace Moku.Services;

internal sealed class NetworkStatus : IDisposable
{
	private const int EthernetType = 6;

	private const int WifiType = 71;

	private static readonly TimeSpan SignalEvery = TimeSpan.FromSeconds(30L);

	private readonly Timer _timer;

	private volatile object _current = new NetworkSnapshot(NetworkKind.None, 0);

	public NetworkSnapshot Current => (NetworkSnapshot)_current;

	public event Action? Changed;

	public NetworkStatus()
	{
		_timer = new Timer(delegate
		{
			Refresh();
		}, null, TimeSpan.Zero, SignalEvery);
		NetworkInformation.NetworkStatusChanged += OnStatusChanged;
	}

	private void OnStatusChanged(object sender)
	{
		Refresh();
	}

	private void Refresh()
	{
		NetworkSnapshot networkSnapshot;
		try
		{
			networkSnapshot = Read();
		}
		catch (Exception ex)
		{
			Log.Write("Network status: " + ex.Message);
			return;
		}
		if (!(networkSnapshot == Current))
		{
			_current = networkSnapshot;
			this.Changed?.Invoke();
		}
	}

	private static NetworkSnapshot Read()
	{
		ConnectionProfile internetConnectionProfile = NetworkInformation.GetInternetConnectionProfile();
		if ((object)internetConnectionProfile == null || internetConnectionProfile.GetNetworkConnectivityLevel() == NetworkConnectivityLevel.None)
		{
			return new NetworkSnapshot(NetworkKind.None, 0);
		}
		if (internetConnectionProfile.IsWlanConnectionProfile)
		{
			return new NetworkSnapshot(NetworkKind.Wifi, internetConnectionProfile.GetSignalBars().GetValueOrDefault());
		}
		return internetConnectionProfile.NetworkAdapter?.IanaInterfaceType switch
		{
			6u => new NetworkSnapshot(NetworkKind.Ethernet, 0), 
			71u => new NetworkSnapshot(NetworkKind.Wifi, internetConnectionProfile.GetSignalBars().GetValueOrDefault()), 
			_ => new NetworkSnapshot(NetworkKind.Other, 0), 
		};
	}

	public void Dispose()
	{
		NetworkInformation.NetworkStatusChanged -= OnStatusChanged;
		_timer.Dispose();
	}
}
