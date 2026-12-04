using System.Collections.Generic;
using Godot;

/// <summary>
/// Sistem Pathfinding berbasis peta grid (A* dan BFS) yang membaca hitbox
/// dari TileMapLayer (Lantai & Perabotan) agar musuh tidak menembus dinding/furnitur.
/// </summary>
public partial class GridPathfinder : RefCounted
{
	public bool UseBfs { get; set; } = false; // false = A*, true = BFS

	private TileMapLayer _floorLayer;
	private TileMapLayer _furnitureLayer;
	private Rect2I _bounds;
	private readonly HashSet<Vector2I> _blockedCells = new();

	private static readonly Vector2I[] Directions =
	{
		new Vector2I(1, 0),
		new Vector2I(-1, 0),
		new Vector2I(0, 1),
		new Vector2I(0, -1)
	};

	/// <summary>
	/// Membangun grid rintangan dari TileMapLayer ruangan saat ini.
	/// </summary>
	public void BuildFromTileMaps(TileMapLayer floorLayer, TileMapLayer furnitureLayer)
	{
		_floorLayer = floorLayer;
		_furnitureLayer = furnitureLayer;
		_blockedCells.Clear();

		if (_floorLayer == null) return;

		_bounds = _floorLayer.GetUsedRect();

		for (int x = _bounds.Position.X; x < _bounds.End.X; x++)
		{
			for (int y = _bounds.Position.Y; y < _bounds.End.Y; y++)
			{
				var cell = new Vector2I(x, y);
				if (IsCellBlockedInTileMaps(cell))
				{
					_blockedCells.Add(cell);
				}
			}
		}
	}

	private bool IsCellBlockedInTileMaps(Vector2I cell)
	{
		if (_floorLayer == null || _floorLayer.GetCellSourceId(cell) == -1)
		{
			return true;
		}

		TileData floorData = _floorLayer.GetCellTileData(cell);
		if (floorData != null && floorData.GetCollisionPolygonsCount(0) > 0)
		{
			return true;
		}

		if (_furnitureLayer != null && _furnitureLayer.GetCellSourceId(cell) != -1)
		{
			TileData furnData = _furnitureLayer.GetCellTileData(cell);
			if (furnData != null && furnData.GetCollisionPolygonsCount(0) > 0)
			{
				return true;
			}
		}

		return false;
	}

	public bool IsWalkable(Vector2I cell)
	{
		return _bounds.HasPoint(cell) && !_blockedCells.Contains(cell);
	}

	/// <summary>
	/// Menghitung daftar titik tujuan (world position) dari startGlobal ke goalGlobal.
	/// </summary>
	public List<Vector2> FindPath(Vector2 startGlobal, Vector2 goalGlobal)
	{
		var result = new List<Vector2>();
		if (_floorLayer == null)
		{
			result.Add(goalGlobal);
			return result;
		}

		Vector2I startCell = FindNearestWalkable(_floorLayer.LocalToMap(_floorLayer.ToLocal(startGlobal)));
		Vector2I goalCell = FindNearestWalkable(_floorLayer.LocalToMap(_floorLayer.ToLocal(goalGlobal)));

		if (startCell == goalCell)
		{
			result.Add(goalGlobal);
			return result;
		}

		var cameFrom = new Dictionary<Vector2I, Vector2I>();
		bool found = UseBfs
			? RunBfs(startCell, goalCell, cameFrom)
			: RunAStar(startCell, goalCell, cameFrom);

		if (!found)
		{
			result.Add(goalGlobal);
			return result;
		}

		// Susun ulang jalur dari goal ke start, lalu balik urutannya
		var cellPath = new List<Vector2I>();
		Vector2I current = goalCell;
		while (current != startCell)
		{
			cellPath.Add(current);
			current = cameFrom[current];
		}
		cellPath.Reverse();

		foreach (var cell in cellPath)
		{
			result.Add(_floorLayer.ToGlobal(_floorLayer.MapToLocal(cell)));
		}

		return result;
	}

	private bool RunBfs(Vector2I start, Vector2I goal, Dictionary<Vector2I, Vector2I> cameFrom)
	{
		var queue = new Queue<Vector2I>();
		var visited = new HashSet<Vector2I> { start };
		queue.Enqueue(start);

		while (queue.Count > 0)
		{
			Vector2I current = queue.Dequeue();
			if (current == goal) return true;

			foreach (var dir in Directions)
			{
				Vector2I next = current + dir;
				if (!IsWalkable(next) || visited.Contains(next)) continue;

				visited.Add(next);
				cameFrom[next] = current;
				queue.Enqueue(next);
			}
		}

		return false;
	}

	private bool RunAStar(Vector2I start, Vector2I goal, Dictionary<Vector2I, Vector2I> cameFrom)
	{
		var openSet = new PriorityQueue<Vector2I, float>();
		var gScore = new Dictionary<Vector2I, float> { [start] = 0f };
		openSet.Enqueue(start, Heuristic(start, goal));

		while (openSet.Count > 0)
		{
			Vector2I current = openSet.Dequeue();
			if (current == goal) return true;

			float currentG = gScore[current];

			foreach (var dir in Directions)
			{
				Vector2I next = current + dir;
				if (!IsWalkable(next)) continue;

				float tentativeG = currentG + 1f;
				if (!gScore.TryGetValue(next, out float existingG) || tentativeG < existingG)
				{
					cameFrom[next] = current;
					gScore[next] = tentativeG;
					float fScore = tentativeG + Heuristic(next, goal);
					openSet.Enqueue(next, fScore);
				}
			}
		}

		return false;
	}

	private static float Heuristic(Vector2I a, Vector2I b)
	{
		return Mathf.Abs(a.X - b.X) + Mathf.Abs(a.Y - b.Y);
	}

	private Vector2I FindNearestWalkable(Vector2I origin)
	{
		if (IsWalkable(origin)) return origin;

		for (int radius = 1; radius <= 4; radius++)
		{
			for (int dx = -radius; dx <= radius; dx++)
			{
				for (int dy = -radius; dy <= radius; dy++)
				{
					var candidate = new Vector2I(origin.X + dx, origin.Y + dy);
					if (IsWalkable(candidate)) return candidate;
				}
			}
		}

		return origin;
	}
}
