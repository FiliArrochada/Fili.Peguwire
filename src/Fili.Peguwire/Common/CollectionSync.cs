using System.Collections.ObjectModel;

namespace Fili.Peguwire.Common;

/// <summary>Brings an <see cref="ObservableCollection{T}"/> to a wanted order with removes, moves and inserts only.</summary>
public static class CollectionSync
{
    /// <summary>
    /// Makes <paramref name="items"/> equal <paramref name="wanted"/> (by reference). Items that stay are
    /// moved, never removed and added again, so a list keeps its selection.
    /// </summary>
    public static void SyncTo<T>(this ObservableCollection<T> items, IReadOnlyList<T> wanted) where T : class
    {
        var keep = new HashSet<T>(wanted, ReferenceEqualityComparer.Instance);
        for (var i = items.Count - 1; i >= 0; i--)
        {
            if (!keep.Contains(items[i]))
                items.RemoveAt(i);
        }

        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < items.Count && ReferenceEquals(items[i], wanted[i]))
                continue;
            var at = -1;
            for (var j = i + 1; j < items.Count; j++)
            {
                if (ReferenceEquals(items[j], wanted[i]))
                {
                    at = j;
                    break;
                }
            }

            if (at >= 0)
                items.Move(at, i);
            else
                items.Insert(i, wanted[i]);
        }
    }
}
