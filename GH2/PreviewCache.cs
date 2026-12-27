// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using Eto.Drawing;

namespace WireSensei.GH2
{
    /// <summary>
    /// Bounded least-recently-used cache of GH2 component preview bitmaps for
    /// one palette instance. All access happens on the palette's UI thread.
    /// Null results are cached as loaded failures so a component without a
    /// preview falls back to metadata without paying the draw cost again.
    /// </summary>
    internal sealed class PreviewCache : IDisposable
    {
        /// <summary>Maximum number of preview entries kept in memory.</summary>
        internal const int Capacity=64;
        /// <summary>
        /// Shared cross-popup cache so reopening the palette keeps already
        /// rendered previews. Bounded to Capacity bitmaps for the session.
        /// </summary>
        internal static readonly PreviewCache Shared=new PreviewCache();

        /// <summary>One cached preview; Image is null when drawing failed or returned null.</summary>
        sealed class Item
        {
            internal Bitmap Image;
            internal LinkedListNode<Guid> Node;
        }

        /// <summary>Lookup by catalog proxy ID.</summary>
        readonly Dictionary<Guid,Item> items=new Dictionary<Guid,Item>();
        /// <summary>Most recently used IDs at the front; last node is evicted first.</summary>
        readonly LinkedList<Guid> order=new LinkedList<Guid>();
        bool disposed;

        /// <summary>
        /// Returns true when the ID is cached, including a cached failed draw.
        /// A hit moves the entry to the front of the LRU list.
        /// </summary>
        internal bool TryGet(Guid id,out Bitmap image)
        {
            Item item;
            if(!items.TryGetValue(id,out item))
            {
                image=null;
                return false;
            }
            MoveToFront(item);
            image=item.Image;
            return true;
        }

        /// <summary>Moves an existing cached item's LRU node to the front once.</summary>
        void MoveToFront(Item item)
        {
            if(item.Node==order.First)return;
            order.Remove(item.Node);
            order.AddFirst(item.Node);
        }

        /// <summary>
        /// Stores a rendered bitmap or null failure for an ID, evicting and
        /// disposing the oldest bitmap when the bounded capacity is exceeded.
        /// </summary>
        internal void Store(Guid id,Bitmap image)
        {
            if(disposed)
            {
                image?.Dispose();
                return;
            }
            Item existing;
            if(items.TryGetValue(id,out existing))
            {
                // Replace an existing failed/old bitmap and keep the entry fresh.
                if(!ReferenceEquals(existing.Image,image))existing.Image?.Dispose();
                existing.Image=image;
                MoveToFront(existing);
                return;
            }
            var item=new Item{Image=image,Node=new LinkedListNode<Guid>(id)};
            items[id]=item;
            order.AddFirst(item.Node);
            while(order.Count>Capacity)
            {
                var last=order.Last;
                order.RemoveLast();
                Item evicted;
                if(items.TryGetValue(last.Value,out evicted))
                {
                    items.Remove(last.Value);
                    evicted.Image?.Dispose();
                }
            }
        }

        /// <summary>Disposes all bitmaps while keeping the cache usable for new previews.</summary>
        internal void Clear()
        {
            foreach(var item in items.Values)item.Image?.Dispose();
            items.Clear();
            order.Clear();
        }

        /// <summary>Disposes every cached bitmap and clears the cache permanently.</summary>
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            Clear();
        }
    }
}
