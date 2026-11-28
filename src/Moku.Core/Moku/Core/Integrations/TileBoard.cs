using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Integrations;

public sealed class TileBoard
{
	public const int Capacity = 8;

	public static readonly TileBoard Empty = new TileBoard(Array.Empty<Tile>());

	private readonly Tile[] _tiles;

	public IReadOnlyList<Tile> Tiles => _tiles;

	public int Count => _tiles.Length;

	private TileBoard(Tile[] tiles)
	{
		_tiles = tiles;
	}

	public TileBoard Apply(TileRequest request, DateTimeOffset now)
	{
		if (request.Remove)
		{
			return Remove(request.Id);
		}
		Tile tile = new Tile(request.Id, request.Title, request.Value, request.Detail, request.Progress, request.State, now, now.AddSeconds(request.TtlSeconds));
		int num = Array.FindIndex(_tiles, (Tile t) => t.Id == request.Id);
		if (num >= 0)
		{
			Tile[] obj = (Tile[])_tiles.Clone();
			obj[num] = tile;
			return new TileBoard(obj);
		}
		Tile[] array = ((_tiles.Length < 8) ? _tiles : WithoutOldest(_tiles));
		int num2 = 0;
		Tile[] array2 = new Tile[1 + array.Length];
		ReadOnlySpan<Tile> readOnlySpan = new ReadOnlySpan<Tile>(array);
		readOnlySpan.CopyTo(new Span<Tile>(array2).Slice(num2, readOnlySpan.Length));
		num2 += readOnlySpan.Length;
		array2[num2] = tile;
		return new TileBoard(array2);
	}

	public TileBoard Remove(string id)
	{
		if (Array.FindIndex(_tiles, (Tile t) => t.Id == id) < 0)
		{
			return this;
		}
		return new TileBoard(_tiles.Where((Tile t) => t.Id != id).ToArray());
	}

	public TileBoard Prune(DateTimeOffset now)
	{
		if (!_tiles.Any((Tile t) => t.ExpiresAt <= now))
		{
			return this;
		}
		return new TileBoard(_tiles.Where((Tile t) => t.ExpiresAt > now).ToArray());
	}

	private static Tile[] WithoutOldest(Tile[] tiles)
	{
		int oldest = 0;
		for (int j = 1; j < tiles.Length; j++)
		{
			if (tiles[j].UpdatedAt < tiles[oldest].UpdatedAt)
			{
				oldest = j;
			}
		}
		return tiles.Where((Tile _, int i) => i != oldest).ToArray();
	}
}
