using UnityEngine;

namespace HellSchool
{
    public enum ItemType { None, Marker, HotSauce, Superglue, Soap, RubberDuck, HallPass }

    public static class Items
    {
        public static string Name(ItemType t)
        {
            switch (t)
            {
                case ItemType.Marker: return "Перманентный маркер";
                case ItemType.HotSauce: return "Острый соус «Адский»";
                case ItemType.Superglue: return "Суперклей";
                case ItemType.Soap: return "Жидкое мыло";
                case ItemType.RubberDuck: return "Резиновая уточка";
                case ItemType.HallPass: return "Пропуск в туалет";
                default: return "";
            }
        }

        public static Color Tint(ItemType t)
        {
            switch (t)
            {
                case ItemType.Marker: return new Color(0.12f, 0.12f, 0.15f);
                case ItemType.HotSauce: return new Color(0.9f, 0.15f, 0.1f);
                case ItemType.Superglue: return new Color(0.95f, 0.85f, 0.2f);
                case ItemType.Soap: return new Color(0.55f, 0.9f, 0.95f);
                case ItemType.RubberDuck: return new Color(1f, 0.85f, 0.1f);
                case ItemType.HallPass: return new Color(0.3f, 0.75f, 0.35f);
                default: return Color.white;
            }
        }
    }
}
