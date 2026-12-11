using System;
using System.Collections.Generic;

namespace AshenOath.Utilities
{
    public interface IPoolable
    {
        /// <summary>True while the object is checked out of its pool.</summary>
        bool InUse { get; set; }
        /// <summary>Incremented every time the object is handed out; stale handles compare against it.</summary>
        int Generation { get; set; }
    }

    /// <summary>
    /// Pool of plain C# objects. Storage capacity (how many instances exist) is separate from the
    /// active count. Returning an object twice is detected and ignored, and logged once per object.
    /// </summary>
    public sealed class ObjectPool<T> where T : class, IPoolable
    {
        readonly Stack<T> _free = new Stack<T>();
        readonly Func<T> _create;
        readonly Action<T> _onGet;
        readonly Action<T> _onRelease;

        public int Created { get; private set; }
        public int ActiveCount { get; private set; }
        public int DoubleReleaseCount { get; private set; }

        public ObjectPool(Func<T> create, Action<T> onGet = null, Action<T> onRelease = null, int prewarm = 0)
        {
            _create = create ?? throw new ArgumentNullException(nameof(create));
            _onGet = onGet;
            _onRelease = onRelease;
            for (int i = 0; i < prewarm; i++)
            {
                var item = _create();
                Created++;
                item.InUse = false;
                _free.Push(item);
            }
        }

        public T Get()
        {
            T item;
            if (_free.Count > 0) item = _free.Pop();
            else { item = _create(); Created++; }
            item.InUse = true;
            item.Generation++;
            ActiveCount++;
            _onGet?.Invoke(item);
            return item;
        }

        /// <summary>Returns the object; a second release of the same checkout is ignored.</summary>
        public bool Release(T item)
        {
            if (item == null) return false;
            if (!item.InUse)
            {
                DoubleReleaseCount++;
                if (DoubleReleaseCount <= 5)
                    UnityEngine.Debug.LogWarning($"[Pool] Ignored a second release of {typeof(T).Name}.");
                return false;
            }
            item.InUse = false;
            ActiveCount--;
            _onRelease?.Invoke(item);
            _free.Push(item);
            return true;
        }
    }

    /// <summary>Weak reference to a pooled object that becomes invalid once the object is recycled.</summary>
    public readonly struct PoolHandle<T> where T : class, IPoolable
    {
        public readonly T Target;
        public readonly int Generation;

        public PoolHandle(T target)
        {
            Target = target;
            Generation = target?.Generation ?? 0;
        }

        public bool IsValid => Target != null && Target.InUse && Target.Generation == Generation;
    }
}
