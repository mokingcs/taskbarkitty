using System;
using System.Collections.Generic;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>What her golden fish buy. Yours for good, and on all your PCs; which of it is in use stays on each PC, like her other looks.</summary>
    public sealed class Shop
    {
        public enum Kind { Yarn, Cushion, Hat }
        public sealed class Item
        {
            /// <summary>Its name in the journal: letters only, and never another one.</summary>
            public string Id, Name; public Kind Kind; public int Price;
            /// <summary>Which of the yarns or cushions of <see cref="CatArt"/>, or which <see cref="Hat"/>.</summary>
            public int Look;
        }

        static Item New(string id, string name, Kind kind, int look, int price) { return new Item { Id = id, Name = name, Kind = kind, Look = look, Price = price }; }

        /// <summary>The ones without a price were there all along.</summary>
        public static readonly Item[] Items =
        {
            New("redYarn", "Red yarn", Kind.Yarn, 0, 0), New("blueYarn", "Blue yarn", Kind.Yarn, 1, 5), New("greenYarn", "Green yarn", Kind.Yarn, 2, 5), New("rainbowYarn", "Rainbow yarn", Kind.Yarn, 3, 15),
            New("redCushion", "Red cushion", Kind.Cushion, 0, 0), New("blueCushion", "Blue cushion", Kind.Cushion, 1, 10), New("greenCushion", "Green cushion", Kind.Cushion, 2, 10), New("purpleCushion", "Purple cushion", Kind.Cushion, 3, 10), New("goldCushion", "Golden cushion", Kind.Cushion, 4, 30),
            New("wreath", "Flower wreath", Kind.Hat, (int)Hat.Wreath, 20), New("cap", "Graduate's cap", Kind.Hat, (int)Hat.Cap, 50),
        };

        readonly Action<string, string> set;
        readonly Journal journal;
        readonly Study study;
        int yarn, cushion;

        public Shop(Func<string, string> get, Action<string, string> set, Journal journal, Study study)
        {
            this.set = set; this.journal = journal; this.study = study;
            yarn = Kept(get("Yarn"), Kind.Yarn); cushion = Kept(get("Cushion"), Kind.Cushion);
        }

        static int Kept(string id, Kind kind) { return Items.FirstOrDefault(i => i.Id == id && i.Kind == kind)?.Look ?? 0; }

        public bool Has(Item item) { return item.Price == 0 || journal.Total("own" + item.Id) > 0; }
        public bool Has(Hat hat) { return Items.Any(i => i.Kind == Kind.Hat && i.Look == (int)hat && Has(i)); }

        /// <returns>False when it is yours already, or there are too few fish.</returns>
        public bool Buy(Item item)
        {
            if (Has(item) || study.Fish < item.Price) return false;
            journal.Add("spent", item.Price); journal.Add("own" + item.Id, 1);
            return true;
        }

        /// <summary>For yarn and cushions. A hat is put on like any other.</summary>
        public void Use(Item item)
        {
            if (!Has(item)) return;
            if (item.Kind == Kind.Yarn) { yarn = item.Look; set("Yarn", item.Id); }
            else if (item.Kind == Kind.Cushion) { cushion = item.Look; set("Cushion", item.Id); }
            Lay();
        }

        public bool Uses(Item item) { return item.Kind == Kind.Yarn ? yarn == item.Look : item.Kind == Kind.Cushion && cushion == item.Look; }

        /// <summary>From now on she is drawn with it.</summary>
        public void Lay() { CatArt.Yarn = yarn; CatArt.Cushion = cushion; }
    }
}
