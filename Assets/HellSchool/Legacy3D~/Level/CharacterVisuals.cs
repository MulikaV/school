using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Builds placeholder characters and props out of Unity primitives.
    /// Replace with Mixamo / artist models later: everything is under one "Visual" child.
    /// </summary>
    public static class CharacterVisuals
    {
        public static readonly Color Ink = new Color(0.07f, 0.05f, 0.09f);

        public static GameObject Prim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Color color,
            float outline = ToonMaterials.OutlineNormal, bool keepCollider = false, string name = null, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            if (name != null) go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
            go.GetComponent<Renderer>().sharedMaterial = ToonMaterials.Get(color, outline);
            if (!keepCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
                go.layer = Layout.CharacterLayer;
            }
            return go;
        }

        static Transform Root(Transform parent, string name = "Visual")
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            return root;
        }

        static void Face(Transform root, float headY, float headR, Color skin)
        {
            Prim(PrimitiveType.Sphere, root, new Vector3(0f, headY, 0f), Vector3.one * headR * 2f, skin, ToonMaterials.OutlineNormal, name: "Head");
            float ez = headR * 0.86f, ey = headY + headR * 0.12f;
            Prim(PrimitiveType.Sphere, root, new Vector3(-headR * 0.36f, ey, ez), new Vector3(0.085f, 0.11f, 0.05f), Color.white, 0.006f, name: "EyeL");
            Prim(PrimitiveType.Sphere, root, new Vector3(headR * 0.36f, ey, ez), new Vector3(0.085f, 0.11f, 0.05f), Color.white, 0.006f, name: "EyeR");
            Prim(PrimitiveType.Sphere, root, new Vector3(-headR * 0.36f, ey, ez + 0.02f), new Vector3(0.045f, 0.06f, 0.03f), Ink, 0f, name: "PupilL");
            Prim(PrimitiveType.Sphere, root, new Vector3(headR * 0.36f, ey, ez + 0.02f), new Vector3(0.045f, 0.06f, 0.03f), Ink, 0f, name: "PupilR");
        }

        static Transform Body(Transform root, float scale, Color top, Color legs, Color skin, Color shoes)
        {
            Prim(PrimitiveType.Cube, root, new Vector3(-0.11f, 0.36f, 0f) * scale, new Vector3(0.15f, 0.72f, 0.17f) * scale, legs, name: "LegL");
            Prim(PrimitiveType.Cube, root, new Vector3(0.11f, 0.36f, 0f) * scale, new Vector3(0.15f, 0.72f, 0.17f) * scale, legs, name: "LegR");
            Prim(PrimitiveType.Cube, root, new Vector3(-0.11f, 0.05f, 0.04f) * scale, new Vector3(0.17f, 0.1f, 0.26f) * scale, shoes, name: "ShoeL");
            Prim(PrimitiveType.Cube, root, new Vector3(0.11f, 0.05f, 0.04f) * scale, new Vector3(0.17f, 0.1f, 0.26f) * scale, shoes, name: "ShoeR");
            Prim(PrimitiveType.Capsule, root, new Vector3(0f, 1.0f, 0f) * scale, new Vector3(0.46f, 0.36f, 0.3f) * scale, top, name: "Torso");
            Prim(PrimitiveType.Cube, root, new Vector3(-0.3f, 0.98f, 0f) * scale, new Vector3(0.12f, 0.55f, 0.13f) * scale, top, name: "ArmL", euler: new Vector3(0f, 0f, -8f));
            Prim(PrimitiveType.Cube, root, new Vector3(0.3f, 0.98f, 0f) * scale, new Vector3(0.12f, 0.55f, 0.13f) * scale, top, name: "ArmR", euler: new Vector3(0f, 0f, 8f));
            Prim(PrimitiveType.Sphere, root, new Vector3(-0.33f, 0.68f, 0f) * scale, Vector3.one * 0.11f * scale, skin, name: "HandL");
            Prim(PrimitiveType.Sphere, root, new Vector3(0.33f, 0.68f, 0f) * scale, Vector3.one * 0.11f * scale, skin, name: "HandR");
            var hand = new GameObject("HandSocket").transform;
            hand.SetParent(root, false);
            hand.localPosition = new Vector3(0.34f, 0.72f, 0.12f) * scale;
            return hand;
        }

        public static Transform BuildStudentHero(Transform parent, Hero hero, out Transform hand)
        {
            var root = Root(parent);
            if (hero == Hero.Leo)
            {
                Color skin = new Color(0.78f, 0.56f, 0.4f);
                hand = Body(root, 1f, new Color(0.2f, 0.45f, 0.85f), new Color(0.25f, 0.3f, 0.45f), skin, Color.white);
                Face(root, 1.58f, 0.21f, skin);
                // backwards cap + hood
                Prim(PrimitiveType.Sphere, root, new Vector3(0f, 1.68f, -0.01f), new Vector3(0.44f, 0.24f, 0.44f), new Color(0.85f, 0.2f, 0.2f), name: "Cap");
                Prim(PrimitiveType.Cube, root, new Vector3(0f, 1.66f, -0.24f), new Vector3(0.26f, 0.04f, 0.16f), new Color(0.85f, 0.2f, 0.2f), name: "CapBrim");
                Prim(PrimitiveType.Sphere, root, new Vector3(0f, 1.3f, -0.15f), new Vector3(0.4f, 0.2f, 0.18f), new Color(0.16f, 0.36f, 0.7f), name: "Hood");
                // skateboard on the back
                Prim(PrimitiveType.Cube, root, new Vector3(0f, 1.0f, -0.24f), new Vector3(0.22f, 0.75f, 0.04f), new Color(0.95f, 0.6f, 0.15f), name: "Skateboard");
            }
            else
            {
                Color skin = new Color(0.98f, 0.82f, 0.7f);
                hand = Body(root, 1f, new Color(0.62f, 0.3f, 0.78f), new Color(0.95f, 0.78f, 0.2f), skin, new Color(0.9f, 0.3f, 0.45f));
                Face(root, 1.58f, 0.21f, skin);
                Color hair = new Color(0.85f, 0.38f, 0.12f);
                Prim(PrimitiveType.Sphere, root, new Vector3(0f, 1.66f, -0.03f), new Vector3(0.46f, 0.3f, 0.46f), hair, name: "Hair");
                Prim(PrimitiveType.Sphere, root, new Vector3(-0.22f, 1.78f, -0.02f), Vector3.one * 0.18f, hair, name: "BunL");
                Prim(PrimitiveType.Sphere, root, new Vector3(0.22f, 1.78f, -0.02f), Vector3.one * 0.18f, hair, name: "BunR");
                // drama-club scarf
                Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 1.36f, 0f), new Vector3(0.38f, 0.05f, 0.32f), new Color(0.2f, 0.75f, 0.7f), name: "Scarf");
            }
            return root;
        }

        public static Transform BuildCoach(Transform parent, out Transform backSocket)
        {
            var root = Root(parent);
            Color skin = new Color(0.95f, 0.72f, 0.6f);
            Color suit = new Color(0.82f, 0.16f, 0.14f);
            Body(root, 1.15f, suit, suit, skin, Color.white);
            // white stripes on the tracksuit
            Prim(PrimitiveType.Cube, root, new Vector3(-0.355f, 1.13f, 0f), new Vector3(0.03f, 0.62f, 0.15f), Color.white, 0f, name: "StripeL", euler: new Vector3(0f, 0f, -8f));
            Prim(PrimitiveType.Cube, root, new Vector3(0.355f, 1.13f, 0f), new Vector3(0.03f, 0.62f, 0.15f), Color.white, 0f, name: "StripeR", euler: new Vector3(0f, 0f, 8f));
            // broad chest
            Prim(PrimitiveType.Sphere, root, new Vector3(0f, 1.32f, 0.04f), new Vector3(0.62f, 0.36f, 0.38f), suit, name: "Chest");
            Face(root, 1.86f, 0.24f, skin);
            Prim(PrimitiveType.Cube, root, new Vector3(0f, 1.78f, 0.22f), new Vector3(0.24f, 0.06f, 0.06f), new Color(0.35f, 0.22f, 0.12f), name: "Mustache");
            // cap
            Color cap = new Color(0.12f, 0.2f, 0.45f);
            Prim(PrimitiveType.Sphere, root, new Vector3(0f, 1.98f, -0.01f), new Vector3(0.5f, 0.26f, 0.5f), cap, name: "Cap");
            Prim(PrimitiveType.Cube, root, new Vector3(0f, 1.95f, 0.27f), new Vector3(0.3f, 0.04f, 0.2f), cap, name: "CapBrim");
            // whistle on a cord
            Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 1.47f, 0.24f), new Vector3(0.06f, 0.04f, 0.06f), new Color(1f, 0.85f, 0.1f), 0.008f, name: "Whistle", euler: new Vector3(90f, 0f, 0f));
            backSocket = new GameObject("BackSocket").transform;
            backSocket.SetParent(root, false);
            backSocket.localPosition = new Vector3(0f, 0.55f, -0.32f);
            return root;
        }

        static readonly Color[] Shirts =
        {
            new Color(0.3f, 0.7f, 0.4f), new Color(0.95f, 0.55f, 0.2f), new Color(0.3f, 0.55f, 0.9f), new Color(0.9f, 0.4f, 0.6f),
            new Color(0.95f, 0.85f, 0.3f), new Color(0.5f, 0.4f, 0.8f), new Color(0.2f, 0.6f, 0.65f), new Color(0.8f, 0.25f, 0.3f),
        };
        static readonly Color[] Skins =
        {
            new Color(0.98f, 0.82f, 0.7f), new Color(0.78f, 0.56f, 0.4f), new Color(0.55f, 0.36f, 0.24f), new Color(0.92f, 0.72f, 0.55f),
        };
        static readonly Color[] Hairs =
        {
            new Color(0.15f, 0.1f, 0.08f), new Color(0.45f, 0.28f, 0.12f), new Color(0.9f, 0.75f, 0.35f), new Color(0.6f, 0.2f, 0.1f),
        };

        public static Transform BuildStudent(Transform parent, int seed)
        {
            var root = Root(parent);
            Color skin = Skins[seed % Skins.Length];
            Body(root, 0.95f, Shirts[seed % Shirts.Length], new Color(0.25f, 0.28f, 0.4f), skin, new Color(0.9f, 0.9f, 0.9f));
            Face(root, 1.5f, 0.2f, skin);
            Prim(PrimitiveType.Sphere, root, new Vector3(0f, 1.6f, -0.03f), new Vector3(0.42f, 0.26f, 0.42f), Hairs[(seed / 2) % Hairs.Length], name: "Hair");
            Prim(PrimitiveType.Cube, root, new Vector3(0f, 1.0f, -0.22f), new Vector3(0.32f, 0.38f, 0.16f), Shirts[(seed + 3) % Shirts.Length] * 0.8f, name: "Backpack");
            return root;
        }

        public static GameObject BuildItemVisual(ItemType type, Transform parent, float scale = 1f)
        {
            var root = new GameObject("Item_" + type);
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * scale;
            Color c = Items.Tint(type);
            switch (type)
            {
                case ItemType.Marker:
                    Prim(PrimitiveType.Cylinder, root.transform, Vector3.zero, new Vector3(0.05f, 0.11f, 0.05f), c, 0.01f, euler: new Vector3(0f, 0f, 90f));
                    Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0.12f, 0f, 0f), new Vector3(0.052f, 0.03f, 0.052f), Color.white, 0.01f, euler: new Vector3(0f, 0f, 90f));
                    break;
                case ItemType.HotSauce:
                    Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.08f, 0.08f, 0.08f), c, 0.01f);
                    Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.2f, 0f), new Vector3(0.03f, 0.05f, 0.03f), new Color(0.2f, 0.6f, 0.2f), 0.008f);
                    break;
                case ItemType.Superglue:
                    Prim(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.06f, 0f), new Vector3(0.06f, 0.12f, 0.03f), c, 0.01f);
                    Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.15f, 0f), new Vector3(0.015f, 0.03f, 0.015f), Color.white, 0.006f);
                    break;
                case ItemType.Soap:
                    Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.1f, 0f), new Vector3(0.1f, 0.1f, 0.1f), c, 0.01f);
                    Prim(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.23f, 0.02f), new Vector3(0.03f, 0.06f, 0.07f), Color.white, 0.006f);
                    break;
                case ItemType.RubberDuck:
                    Prim(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.07f, 0f), new Vector3(0.16f, 0.12f, 0.2f), c, 0.01f);
                    Prim(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.17f, 0.05f), Vector3.one * 0.1f, c, 0.01f);
                    Prim(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.16f, 0.11f), new Vector3(0.05f, 0.02f, 0.05f), new Color(1f, 0.5f, 0.1f), 0.005f);
                    break;
                case ItemType.HallPass:
                    Prim(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.01f, 0f), new Vector3(0.22f, 0.015f, 0.12f), c, 0.008f);
                    Prim(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.02f, 0f), new Vector3(0.16f, 0.01f, 0.03f), Color.white, 0f);
                    break;
            }
            return root;
        }

        public static void BuildRcCar(Transform parent)
        {
            Prim(PrimitiveType.Cube, parent, new Vector3(0f, 0.09f, 0f), new Vector3(0.22f, 0.08f, 0.34f), new Color(0.95f, 0.35f, 0.1f), 0.01f);
            Prim(PrimitiveType.Cube, parent, new Vector3(0f, 0.15f, -0.03f), new Vector3(0.16f, 0.06f, 0.16f), new Color(0.15f, 0.15f, 0.2f), 0.01f);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -0.12f : 0.12f, z = i < 2 ? 0.11f : -0.11f;
                Prim(PrimitiveType.Cylinder, parent, new Vector3(x, 0.05f, z), new Vector3(0.09f, 0.025f, 0.09f), Ink, 0.005f, euler: new Vector3(0f, 0f, 90f));
            }
            Prim(PrimitiveType.Cylinder, parent, new Vector3(0.07f, 0.3f, -0.1f), new Vector3(0.01f, 0.12f, 0.01f), Ink, 0f);
        }
    }
}
