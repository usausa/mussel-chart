namespace MusselChart;

using System.Collections;
using System.Collections.Specialized;

using MusselChart.Internal;

public sealed class ChartRingBuffer<T> : IReadOnlyList<T>, IChartBuffer, INotifyCollectionChanged
{
    private readonly Lock sync = new();

    private readonly T[] buffer;

    private int head;

    private int count;

    private long sequence;

    private int generation;

    public ChartRingBuffer(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        buffer = new T[capacity];
    }

    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    public int Capacity => buffer.Length;

    public int Count
    {
        get
        {
            lock (sync)
            {
                return count;
            }
        }
    }

    public long Sequence
    {
        get
        {
            lock (sync)
            {
                return sequence;
            }
        }
    }

    public T this[int index]
    {
        get
        {
            lock (sync)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(index);
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, count);
                return buffer[Position(index)];
            }
        }
    }

    public void Push(T item)
    {
        lock (sync)
        {
            buffer[head] = item;
            head = (head + 1) % buffer.Length;
            if (count < buffer.Length)
            {
                count++;
            }

            sequence++;
        }

        CollectionChanged?.Invoke(this, ChartEvents.Reset);
    }

    public void Clear()
    {
        lock (sync)
        {
            Array.Clear(buffer);
            head = 0;
            count = 0;
            generation++;
        }

        CollectionChanged?.Invoke(this, ChartEvents.Reset);
    }

    public T[] ToArray()
    {
        lock (sync)
        {
            var items = new T[count];
            for (var i = 0; i < count; i++)
            {
                items[i] = buffer[Position(i)];
            }

            return items;
        }
    }

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)ToArray()).GetEnumerator();

    internal List<T> CopyTo(List<T> destination)
    {
        lock (sync)
        {
            destination.Clear();
            for (var i = 0; i < count; i++)
            {
                destination.Add(buffer[Position(i)]);
            }

            return destination;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    ChartBufferMark IChartBuffer.Mark()
    {
        lock (sync)
        {
            return new ChartBufferMark(sequence, generation);
        }
    }

    internal ChartBufferRead Read(long afterSequence, int afterGeneration, ChartBufferMark? until, List<T> destination)
    {
        lock (sync)
        {
            var newer = (until is { } mark) && (mark.Generation == generation) ? (int)Math.Clamp(sequence - mark.Sequence, 0, count) : 0;
            var last = sequence - newer;
            var available = count - newer;
            var added = last - afterSequence;
            var appended = (afterSequence >= 0) && (afterGeneration == generation) && (added >= 0) && (added <= available);
            var start = appended ? available - (int)added : 0;
            for (var i = start; i < available; i++)
            {
                destination.Add(buffer[Position(i)]);
            }

            return new ChartBufferRead(appended, last, generation, available);
        }
    }

    internal bool TryGet(long itemSequence, int itemGeneration, out T item)
    {
        lock (sync)
        {
            var index = itemSequence - (sequence - count + 1);
            if ((itemGeneration != generation) || (index < 0) || (index >= count))
            {
                item = default!;
                return false;
            }

            item = buffer[Position((int)index)];
            return true;
        }
    }

    internal bool Contains(T item, long itemSequence, out int itemGeneration)
    {
        lock (sync)
        {
            itemGeneration = generation;
            var index = itemSequence - (sequence - count + 1);
            return (index >= 0) && (index < count) && EqualityComparer<T>.Default.Equals(buffer[Position((int)index)], item);
        }
    }

    internal long Find(T item, long after, out int itemGeneration)
    {
        lock (sync)
        {
            itemGeneration = generation;
            var comparer = EqualityComparer<T>.Default;
            var first = sequence - count + 1;
            for (var i = (int)Math.Max(0, after + 1 - first); i < count; i++)
            {
                if (comparer.Equals(buffer[Position(i)], item))
                {
                    return first + i;
                }
            }

            return -1;
        }
    }

    private int Position(int index) => (head - count + index + buffer.Length) % buffer.Length;
}

internal readonly record struct ChartBufferRead(bool Appended, long Sequence, int Generation, int Count)
{
    public int Revised { get; init; }
}

internal readonly record struct ChartBufferMark(long Sequence, int Generation);

internal interface IChartBuffer
{
    ChartBufferMark Mark();
}
