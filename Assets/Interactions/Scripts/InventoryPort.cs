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
        public abstract void Select(int index);
        public virtual void Changed(Goods goods) {}
    }
}
