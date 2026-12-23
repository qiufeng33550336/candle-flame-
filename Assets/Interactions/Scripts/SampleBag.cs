using System.Collections.Generic;

namespace CandleFlame.Interactions
{
    public sealed class SampleBag : InventoryPort
    {
        readonly List<Goods> slots = new List<Goods> {
            new Goods { title = "火柴盒", description = "可划燃十根火柴，单根照明三十秒。" }
        };
        public override IReadOnlyList<Goods> Slots => slots;
        Goods held;
        public override Goods Held => held;
        void Awake() => Select(0);

        public override bool CanAdd(Goods goods) => slots.Count < 5 && !slots.Contains(goods);
        public override bool TryAdd(Goods goods)
        {
            if (!CanAdd(goods)) return false;
            slots.Add(goods);
            held = goods;
            return true;
        }
        public override bool Remove(Goods goods)
        {
            if (!slots.Remove(goods)) return false;
            if (Held == goods) held = slots.Count > 0 ? slots[0] : null;
            return true;
        }
        public override void Select(int index)
        {
            if (index >= 0 && index < slots.Count) held = slots[index];
        }
    }
}
