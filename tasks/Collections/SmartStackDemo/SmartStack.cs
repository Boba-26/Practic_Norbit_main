using System.Collections;

namespace Norbit.Practice.Collections;

/// <summary>Stores items in last-in, first-out order.</summary>
public sealed class SmartStack<T> : IEnumerable<T>
{
    private const int DefaultCapacity = 4;
    private T[] _items;

    /// <summary>Creates a stack of capacity four.</summary>
    public SmartStack() : this(DefaultCapacity)
    {
    }

    /// <summary>Creates a stack of the given capacity.</summary>
    public SmartStack(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);

        _items = new T[capacity];
    }

    /// <summary>Copies items with the last on top.</summary>
    public SmartStack(IEnumerable<T> items) : this(0)
    {
        ArgumentNullException.ThrowIfNull(items);

        foreach (var item in items)
        {
            Push(item);
        }

        Array.Resize(ref _items, Count);
    }

    /// <summary>Gets the number of items on the stack.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the length of the backing array.</summary>
    public int Capacity => _items.Length;

    /// <summary>Gets or sets the item by depth.</summary>
    public T this[int depth]
    {
        get => _items[GetIndex(depth)];
        set => _items[GetIndex(depth)] = value;
    }

    /// <summary>Adds an item to the top of the stack.</summary>
    public void Push(T item)
    {
        if (Count == Capacity)
        {
            var nextCapacity = Capacity == 0
                ? 1
                : checked(Capacity * 2);
            Array.Resize(ref _items, nextCapacity);
        }

        _items[Count] = item;
        Count++;
    }

    /// <summary>Adds a range with the last on top.</summary>
    public void PushRange(IEnumerable<T> items)
    {
        // Read the source first to support pushing this stack.
        var range = new SmartStack<T>(items);

        for (var index = 0; index < range.Count; index++)
        {
            Push(range._items[index]);
        }
    }

    /// <summary>Removes and returns the top item.</summary>
    public T Pop()
    {
        var item = Peek();
        Count--;
        _items[Count] = default!;
        return item;
    }

    /// <summary>Returns the top item.</summary>
    public T Peek()
    {
        if (Count == 0)
        {
            throw new InvalidOperationException("Стек пуст.");
        }

        return _items[Count - 1];
    }

    /// <summary>Checks if an item is present.</summary>
    public bool Contains(T item)
    {
        return Array.IndexOf(_items, item, 0, Count) >= 0;
    }

    /// <summary>Enumerates items from top to bottom.</summary>
    public IEnumerator<T> GetEnumerator()
    {
        for (var index = Count - 1; index >= 0; index--)
        {
            yield return _items[index];
        }
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    private int GetIndex(int depth)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(depth);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(
            depth, Count);
        return Count - 1 - depth;
    }
}
