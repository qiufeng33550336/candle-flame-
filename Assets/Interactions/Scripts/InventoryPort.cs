using System;
using System.Collections.Generic;
using UnityEngine;

namespace CandleFlame.Interactions
{
    public enum Item { Matches, Candle, Bottle, Knife, Document }
    public enum Kind { Pickup, Door, Window, Tunnel, Hearth, Stand, Sock }

    [Serializable]
    public class Goods
    {
        public Item item;
        public string title, description;
        [TextArea(4, 15)] public string text;
        public int id;
        public int matches = 10;
        public float remaining = 150;
        public bool lit, guarded;
        public int count = 1; // 蜡烛叠放数量（跟 InventorySlot.count 同步）；其他道具的数量看格子
        public GameObject displayPrefab;
    }

    // An adapter must keep stable item identities across selection changes.
    public abstract class InventoryPort : MonoBehaviour
    {
        public abstract IReadOnlyList<Goods> Slots { get; }
        public abstract Goods Held { get; }
        public abstract bool CanAdd(Goods goods);
        public abstract bool TryAdd(Goods goods);
        public abstract bool Remove(Goods goods);

        /// <summary>只拿走一摞里的一件（蜡烛烧完一根、或只放一根到烛台）。默认等同 Remove。</summary>
        public virtual bool RemoveOne(Goods goods) => Remove(goods);
        public abstract void Select(int index);
        public virtual void Changed(Goods goods) {}
    }
}
