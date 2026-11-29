using SmallBizTrackG4.Models;

namespace SmallBizTrackG4.Services
{
    /// <summary>
    /// Generic, thread-safe in-memory repository.
    /// Works for any class that implements IEntity (Product, Customer, Sale...).
    /// Backed by Dictionary&lt;int, T&gt; so lookup by ID is O(1) (the old code used parallel arrays).
    /// </summary>
    public class Repository<T> where T : class, IEntity
    {
        private readonly Dictionary<int, T> _items = new();
        private readonly object _lock = new();
        private int _nextId = 1;

        private static string Kind => typeof(T).Name;

        public int NextId { get { lock (_lock) return _nextId; } }
        public int Count { get { lock (_lock) return _items.Count; } }

        public void Load(IEnumerable<T> items, int nextId)
        {
            lock (_lock)
            {
                _items.Clear();
                foreach (var item in items) _items[item.Id] = item;
                int maxId = _items.Count == 0 ? 0 : _items.Keys.Max();
                _nextId = Math.Max(nextId, maxId + 1);
            }
        }

        public T Add(T item)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            lock (_lock)
            {
                item.Id = _nextId++;      // IDs are never reused, even after a delete
                _items[item.Id] = item;
                return item;
            }
        }

        public T GetById(int id)
        {
            lock (_lock)
            {
                if (!_items.TryGetValue(id, out var item))
                    throw new ItemNotFoundException(Kind, id);
                return item;
            }
        }

        public bool TryGet(int id, out T? item)
        {
            lock (_lock) return _items.TryGetValue(id, out item);
        }

        public bool Remove(int id)
        {
            lock (_lock) return _items.Remove(id);
        }

        /// <summary>Snapshot copy of the list, ordered by Id.</summary>
        public List<T> GetAll()
        {
            lock (_lock) return _items.Values.OrderBy(i => i.Id).ToList();
        }

        public List<T> Find(Predicate<T> match)
        {
            lock (_lock) return _items.Values.Where(i => match(i)).OrderBy(i => i.Id).ToList();
        }
    }
}
