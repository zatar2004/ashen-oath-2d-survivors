using System.Collections.Generic;
using UnityEngine;

namespace AshenOath.World
{
    public interface ISpatialEntity
    {
        Vector2 Position { get; }
        /// <summary>Radius used for overlap queries (the body / hurt radius).</summary>
        float QueryRadius { get; }
    }

    /// <summary>
    /// Uniform grid rebuilt every simulation step from current positions (including knocked-back
    /// entities), so it can never hold stale positions. Queries return entities whose circle
    /// overlaps the query circle.
    /// </summary>
    public sealed class SpatialHash<T> where T : class, ISpatialEntity
    {
        readonly float _cellSize;
        readonly float _invCell;
        readonly Dictionary<long, List<T>> _cells = new Dictionary<long, List<T>>(256);
        readonly Stack<List<T>> _listPool = new Stack<List<T>>();
        readonly List<long> _usedKeys = new List<long>(256);
        float _maxRadius;

        public int Count { get; private set; }

        public SpatialHash(float cellSize)
        {
            _cellSize = Mathf.Max(0.25f, cellSize);
            _invCell = 1f / _cellSize;
        }

        static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;

        public void Clear()
        {
            for (int i = 0; i < _usedKeys.Count; i++)
            {
                var list = _cells[_usedKeys[i]];
                list.Clear();
                _listPool.Push(list);
                _cells.Remove(_usedKeys[i]);
            }
            _usedKeys.Clear();
            Count = 0;
            _maxRadius = 0f;
        }

        public void Insert(T entity)
        {
            Vector2 p = entity.Position;
            long key = Key(Mathf.FloorToInt(p.x * _invCell), Mathf.FloorToInt(p.y * _invCell));
            if (!_cells.TryGetValue(key, out var list))
            {
                list = _listPool.Count > 0 ? _listPool.Pop() : new List<T>(8);
                _cells.Add(key, list);
                _usedKeys.Add(key);
            }
            list.Add(entity);
            Count++;
            if (entity.QueryRadius > _maxRadius) _maxRadius = entity.QueryRadius;
        }

        /// <summary>Appends every entity overlapping the circle to <paramref name="results"/>.</summary>
        public void QueryCircle(Vector2 center, float radius, List<T> results)
        {
            float reach = radius + _maxRadius;
            int minX = Mathf.FloorToInt((center.x - reach) * _invCell);
            int maxX = Mathf.FloorToInt((center.x + reach) * _invCell);
            int minY = Mathf.FloorToInt((center.y - reach) * _invCell);
            int maxY = Mathf.FloorToInt((center.y + reach) * _invCell);
            for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
            {
                if (!_cells.TryGetValue(Key(x, y), out var list)) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    var e = list[i];
                    float r = radius + e.QueryRadius;
                    if ((e.Position - center).sqrMagnitude <= r * r) results.Add(e);
                }
            }
        }

        /// <summary>Nearest entity whose centre lies within maxDistance; null if none.</summary>
        public T Nearest(Vector2 center, float maxDistance, System.Predicate<T> filter = null)
        {
            T best = null;
            float bestSq = maxDistance * maxDistance;
            int minX = Mathf.FloorToInt((center.x - maxDistance) * _invCell);
            int maxX = Mathf.FloorToInt((center.x + maxDistance) * _invCell);
            int minY = Mathf.FloorToInt((center.y - maxDistance) * _invCell);
            int maxY = Mathf.FloorToInt((center.y + maxDistance) * _invCell);
            for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
            {
                if (!_cells.TryGetValue(Key(x, y), out var list)) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    var e = list[i];
                    float d = (e.Position - center).sqrMagnitude;
                    if (d < bestSq && (filter == null || filter(e)))
                    {
                        bestSq = d;
                        best = e;
                    }
                }
            }
            return best;
        }
    }
}
