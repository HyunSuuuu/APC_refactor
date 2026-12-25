using System.Collections.Generic;
using System.IO;
using APC.Data;
using APC.Interaction;
using APC.Site;
using APC.Staff;
using APC.Workshop;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>아이디어 시연 모델 · 프리팹 (물건 11종 · 작업대 5종 · 교육장 · 상차장 3종 · 트럭). `IdeaBuilder`가 부른다.</summary>
    static class IdeaModels
    {
        public const string PrefabFolder = "Assets/Prefabs/Idea";

        static readonly Quaternion Flat = Quaternion.identity;
        static readonly Quaternion Front = Quaternion.Euler(-90f, 0f, 0f); // 앞면(−z)에 붙임

        // ── 물건 (손에 드는 것) ─────────────────────────────

        public static Dictionary<string, GameObject> Items(Material material)
        {
            var made = new Dictionary<string, GameObject>();

            // 냉동 라인 = 파랑 · 하양, 온기 라인 = 주황 · 빨강 — 색 상자(빨강 · 파랑 · 노랑 · 초록)와 헷갈리지 않게 모양을 다 다르게
            Add("PackBox_Cold", Carton(Tint.Ice, Tint.IceDeep).Snow(new Vector3(0f, 0.435f, 0f), 0.3f, Tint.White, Flat).Snow(new Vector3(0f, 0.2f, -0.255f), 0.24f, Tint.White, Front));
            Add("PackBox_Hot", Carton(Tint.Orange, Tint.OrangeDeep).Sun(new Vector3(0f, 0.435f, 0f), 0.32f, Tint.Cream, Flat).Sun(new Vector3(0f, 0.2f, -0.255f), 0.26f, Tint.Cream, Front));

            Add("Pack_Cold", Pouch(Tint.Mint, Tint.White));                           // 아직 물렁한 냉팩 = 연한 민트
            Add("Pack_Frozen", Frosted(Pouch(Tint.IceDeep, Tint.White)));             // 얼린 냉팩 = 진한 파랑 + 서리
            Add("Pack_Hot", Pouch(Tint.Cream, Tint.Orange));                          // 아직 식은 온팩 = 크림
            Add("Pack_Heated", Steaming(Pouch(Tint.RedDeep, Tint.Yellow)));           // 데운 온팩 = 빨강 + 김

            Add("Goods_Fish", Fish());
            Add("Goods_IceCream", IceCream());
            Add("Goods_Bun", Bun());
            Add("Goods_Lunch", Lunch());

            Add("Box_Fresh", Chest(Tint.White, Tint.Frost, Tint.Teal).Snow(new Vector3(0f, 0.2f, -0.262f), 0.26f, Tint.IceDeep, Front));
            Add("Box_Warm", Chest(Tint.Cream, Tint.Orange, Tint.Red).Sun(new Vector3(0f, 0.2f, -0.262f), 0.28f, Tint.OrangeDeep, Front));
            Add("Box_Gift", Gift());
            return made;

            void Add(string name, IdeaShapes shapes)
            {
                var go = Model(name, shapes.Save(name), material, null);
                made[name] = SavePrefab(go, $"{PrefabFolder}/Items/{name}.prefab");
            }
        }

        static IdeaShapes Carton(Tint body, Tint dark) => new IdeaShapes()
            .Round(new Vector3(0f, 0.21f, 0f), new Vector3(0.5f, 0.42f, 0.5f), body, 0.03f)
            .Box(new Vector3(0f, 0.21f, 0f), new Vector3(0.1f, 0.43f, 0.51f), dark)
            .Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.51f, 0.06f, 0.51f), dark);

        static IdeaShapes Pouch(Tint body, Tint stripe) => new IdeaShapes()
            .Round(new Vector3(0f, 0.065f, 0f), new Vector3(0.44f, 0.13f, 0.34f), body, 0.055f)
            .Box(new Vector3(-0.235f, 0.065f, 0f), new Vector3(0.05f, 0.03f, 0.3f), stripe)
            .Box(new Vector3(0.235f, 0.065f, 0f), new Vector3(0.05f, 0.03f, 0.3f), stripe)
            .Round(new Vector3(0f, 0.125f, 0f), new Vector3(0.24f, 0.025f, 0.2f), stripe, 0.01f);

        static IdeaShapes Frosted(IdeaShapes s)
        {
            foreach (var (x, z, h) in new[] { (-0.15f, -0.1f, 0.1f), (0.16f, 0.08f, 0.12f), (0.12f, -0.12f, 0.08f), (-0.14f, 0.11f, 0.09f) })
                s.Tube(new Vector3(x, 0.11f, z), 0.035f, 0.005f, h, 5, Tint.Frost, Quaternion.Euler(z * 160f, 0f, -x * 160f));
            return s.Snow(new Vector3(0f, 0.142f, 0f), 0.17f, Tint.IceDeep, Quaternion.identity);
        }

        static IdeaShapes Steaming(IdeaShapes s)
        {
            foreach (var x in new[] { -0.13f, 0f, 0.13f })
            {
                s.Ball(new Vector3(x, 0.17f, 0f), new Vector3(0.03f, 0.05f, 0.03f), Tint.White, 6);
                s.Ball(new Vector3(x + 0.02f, 0.24f, 0f), new Vector3(0.022f, 0.035f, 0.022f), Tint.White, 6);
            }
            return s;
        }

        // 얼음 양동이에 꽂힌 생선 두 마리
        static IdeaShapes Fish()
        {
            var s = new IdeaShapes().Tube(Vector3.zero, 0.19f, 0.235f, 0.24f, 12, Tint.Steel).Tube(new Vector3(0f, 0.17f, 0f), 0.24f, 0.245f, 0.035f, 12, Tint.SteelDark);
            foreach (var (x, y) in new[] { (-0.1f, 0.07f), (0.09f, -0.1f), (0.12f, 0.1f), (-0.09f, -0.1f), (0f, 0f) }) s.Round(new Vector3(x, 0.25f, y), new Vector3(0.12f, 0.1f, 0.12f), Tint.Frost, 0.02f, Quaternion.Euler(x * 200f, y * 400f, 20f));
            One(new Vector3(-0.08f, 0.36f, -0.02f), Quaternion.Euler(0f, 20f, 18f), Tint.Pink, Tint.PinkDeep);
            One(new Vector3(0.1f, 0.33f, 0.04f), Quaternion.Euler(0f, -30f, -20f), Tint.Teal, Tint.Navy);
            return s;

            void One(Vector3 at, Quaternion q, Tint body, Tint fin) => s
                .Ball(at, new Vector3(0.075f, 0.17f, 0.05f), body, 10, q)
                .Ball(at + q * new Vector3(0.022f, 0f, 0f), new Vector3(0.06f, 0.13f, 0.053f), Tint.White, 8, q)
                .Box(at + q * new Vector3(0f, 0.18f, 0f), new Vector3(0.14f, 0.07f, 0.02f), fin, q)
                .Ball(at + q * new Vector3(0f, -0.08f, -0.045f), Vector3.one * 0.014f, Tint.Ink, 6)
                .Box(at + q * new Vector3(-0.075f, 0.01f, 0f), new Vector3(0.05f, 0.1f, 0.018f), fin, q);
        }

        static IdeaShapes IceCream() => new IdeaShapes()
            .Tube(Vector3.zero, 0.17f, 0.22f, 0.25f, 14, Tint.Pink)
            .Tube(new Vector3(0f, 0.09f, 0f), 0.196f, 0.208f, 0.07f, 14, Tint.White)
            .Tube(new Vector3(0f, 0.25f, 0f), 0.235f, 0.235f, 0.03f, 14, Tint.PinkDeep)
            .Ball(new Vector3(-0.07f, 0.31f, 0f), new Vector3(0.13f, 0.12f, 0.13f), Tint.Cream)
            .Ball(new Vector3(0.09f, 0.31f, 0.02f), new Vector3(0.12f, 0.11f, 0.12f), Tint.CartonDark)
            .Ball(new Vector3(0.01f, 0.41f, 0f), new Vector3(0.11f, 0.1f, 0.11f), Tint.Pink)
            .Ball(new Vector3(0.01f, 0.53f, 0f), Vector3.one * 0.035f, Tint.Red, 8);

        // 대나무 찜기 + 찐빵 셋
        static IdeaShapes Bun() => new IdeaShapes()
            .Tube(Vector3.zero, 0.24f, 0.24f, 0.13f, 16, Tint.Bamboo).Tube(new Vector3(0f, 0.02f, 0f), 0.247f, 0.247f, 0.025f, 16, Tint.WoodDark)
            .Tube(new Vector3(0f, 0.14f, 0f), 0.24f, 0.24f, 0.13f, 16, Tint.Bamboo).Tube(new Vector3(0f, 0.16f, 0f), 0.247f, 0.247f, 0.025f, 16, Tint.WoodDark)
            .Ball(new Vector3(-0.09f, 0.31f, -0.06f), new Vector3(0.105f, 0.09f, 0.105f), Tint.White)
            .Ball(new Vector3(0.1f, 0.31f, -0.04f), new Vector3(0.105f, 0.09f, 0.105f), Tint.White)
            .Ball(new Vector3(0f, 0.31f, 0.1f), new Vector3(0.105f, 0.09f, 0.105f), Tint.White)
            .Ball(new Vector3(-0.09f, 0.4f, -0.06f), Vector3.one * 0.02f, Tint.Red, 6).Ball(new Vector3(0.1f, 0.4f, -0.04f), Vector3.one * 0.02f, Tint.Red, 6).Ball(new Vector3(0f, 0.4f, 0.1f), Vector3.one * 0.02f, Tint.Red, 6);

        // 보자기로 묶은 2단 도시락
        static IdeaShapes Lunch() => new IdeaShapes()
            .Round(new Vector3(0f, 0.09f, 0f), new Vector3(0.46f, 0.17f, 0.36f), Tint.RedDeep, 0.03f)
            .Round(new Vector3(0f, 0.255f, 0f), new Vector3(0.46f, 0.15f, 0.36f), Tint.Ink, 0.03f)
            .Box(new Vector3(0f, 0.17f, 0f), new Vector3(0.11f, 0.35f, 0.375f), Tint.Yellow)
            .Box(new Vector3(0f, 0.17f, 0f), new Vector3(0.475f, 0.35f, 0.1f), Tint.Yellow)
            .Bow(new Vector3(0f, 0.35f, 0f), 0.18f, Tint.Yellow, Tint.OrangeDeep);

        // 뚜껑 있는 상자 + 테이프 십자
        static IdeaShapes Chest(Tint body, Tint lid, Tint tape) => new IdeaShapes()
            .Round(new Vector3(0f, 0.17f, 0f), new Vector3(0.49f, 0.34f, 0.49f), body, 0.035f)
            .Round(new Vector3(0f, 0.37f, 0f), new Vector3(0.53f, 0.1f, 0.53f), lid, 0.03f)
            .Box(new Vector3(0f, 0.215f, 0f), new Vector3(0.09f, 0.42f, 0.54f), tape)
            .Box(new Vector3(0f, 0.215f, 0f), new Vector3(0.54f, 0.42f, 0.09f), tape);

        static IdeaShapes Gift() => new IdeaShapes()
            .Round(new Vector3(0f, 0.18f, 0f), new Vector3(0.5f, 0.36f, 0.5f), Tint.Purple, 0.03f)
            .Round(new Vector3(0f, 0.38f, 0f), new Vector3(0.54f, 0.09f, 0.54f), Tint.PurpleDeep, 0.03f)
            .Box(new Vector3(0f, 0.215f, 0f), new Vector3(0.1f, 0.425f, 0.55f), Tint.Gold)
            .Box(new Vector3(0f, 0.215f, 0f), new Vector3(0.55f, 0.425f, 0.1f), Tint.Gold)
            .Bow(new Vector3(0f, 0.43f, 0f), 0.24f, Tint.Gold, Tint.GoldDeep);

        // ── 작업대 ─────────────────────────────

        const float Top = 0.8f; // 작업대 높이

        public sealed class StationSpec
        {
            public StationKind Kind;
            public string Id;
            public Vector2 Body;
            public float[] Inputs, Outputs; // 입력칸 · 출력칸 x (레시피 × 재료 순서)
            public float Work;
            public IdeaShapes Shape;
        }

        public static StationSpec[] Stations() => new[]
        {
            new StationSpec { Kind = StationKind.Open, Id = "StationOpen", Body = new Vector2(3f, 1.5f), Inputs = new[] { -1.15f, -0.6f }, Work = 0.02f, Outputs = new[] { 0.62f, 1.15f }, Shape = OpenTable() },
            new StationSpec { Kind = StationKind.Chill, Id = "StationChill", Body = new Vector2(3f, 1.5f), Inputs = new[] { -1.12f }, Work = 0f, Outputs = new[] { 1.12f }, Shape = Fridge() },
            new StationSpec { Kind = StationKind.Pack, Id = "StationPack", Body = new Vector2(4f, 1.5f), Inputs = new[] { -1.7f, -1.16f, -0.62f, -0.08f }, Work = 0.55f, Outputs = new[] { 1.14f, 1.7f }, Shape = PackTable() },
            new StationSpec { Kind = StationKind.Heat, Id = "StationHeat", Body = new Vector2(3f, 1.5f), Inputs = new[] { -1.12f }, Work = 0f, Outputs = new[] { 1.12f }, Shape = Oven() },
            new StationSpec { Kind = StationKind.Gift, Id = "StationGift", Body = new Vector2(3f, 1.5f), Inputs = new[] { -1.15f, -0.58f }, Work = 0.1f, Outputs = new[] { 1.12f }, Shape = GiftTable() },
        };

        static IdeaShapes Table(float w, Tint body, Tint dark, Tint top) => new IdeaShapes()
            .Round(new Vector3(0f, 0.36f, 0f), new Vector3(w - 0.16f, 0.72f, 1.24f), body, 0.05f)
            .Box(new Vector3(0f, 0.06f, 0f), new Vector3(w - 0.1f, 0.12f, 1.3f), dark)
            .Round(new Vector3(0f, 0.75f, 0f), new Vector3(w, 0.1f, 1.4f), top, 0.03f);

        // 칸 깔개: 입력 = 색, 출력 = 초록 (어디에 놓고 어디서 집는지)
        static IdeaShapes Mats(IdeaShapes s, float y, Tint input, float[] inputs, float[] outputs)
        {
            foreach (var x in inputs) s.Round(new Vector3(x, y, 0f), new Vector3(0.5f, 0.03f, 1.14f), input, 0.012f);
            foreach (var x in outputs) s.Round(new Vector3(x, y, 0f), new Vector3(0.5f, 0.03f, 1.14f), Tint.Green, 0.012f);
            return s;
        }

        internal static IdeaShapes OpenTable() => OpenTable(Tint.Ice, Tint.Navy, Tint.IceDeep, new[] { -1.15f, -0.6f }, new[] { 0.62f, 1.15f });

        internal static IdeaShapes OpenTable(Tint body, Tint dark, Tint input, float[] inputs, float[] outputs) => Mats(Table(3f, body, dark, Tint.Wood), Top + 0.005f, input, inputs, outputs)
            .Round(new Vector3(0.02f, 0.82f, 0f), new Vector3(0.6f, 0.05f, 0.9f), Tint.Teal, 0.02f)                    // 자르는 판
            .Box(new Vector3(0.02f, 0.86f, 0.36f), new Vector3(0.34f, 0.03f, 0.08f), Tint.Steel, Quaternion.Euler(0f, 20f, 0f)) // 칼
            .Round(new Vector3(0.2f, 0.87f, 0.3f), new Vector3(0.16f, 0.06f, 0.1f), Tint.Red, 0.02f, Quaternion.Euler(0f, 20f, 0f))
            .Tube(new Vector3(-1.4f, Top, 0.62f), 0.045f, 0.045f, 1.05f, 8, Tint.SteelDark).Tube(new Vector3(1.4f, Top, 0.62f), 0.045f, 0.045f, 1.05f, 8, Tint.SteelDark)
            .Round(new Vector3(0f, 1.78f, 0.62f), new Vector3(2.95f, 0.32f, 0.1f), Tint.IceDeep, 0.04f)
            .Snow(new Vector3(-0.9f, 1.78f, 0.56f), 0.24f, Tint.White, Quaternion.Euler(-90f, 0f, 0f)).Sun(new Vector3(0.9f, 1.78f, 0.56f), 0.28f, Tint.Yellow, Quaternion.Euler(-90f, 0f, 0f));

        static IdeaShapes Fridge()
        {
            var s = Ledges(Tint.Ice, Tint.Navy, Tint.IceDeep);
            s.Round(new Vector3(0f, 1.1f, 0.05f), new Vector3(1.62f, 2.2f, 1.2f), Tint.White, 0.08f)
                .Box(new Vector3(0f, 0.09f, 0.05f), new Vector3(1.66f, 0.18f, 1.24f), Tint.Navy)
                .Round(new Vector3(0f, 2.24f, 0.05f), new Vector3(1.7f, 0.22f, 1.28f), Tint.IceDeep, 0.05f);
            foreach (var x in new[] { -0.39f, 0.39f })
                s.Round(new Vector3(x, 1.12f, -0.56f), new Vector3(0.7f, 1.7f, 0.06f), Tint.Glass, 0.02f).Box(new Vector3(x, 0.8f, -0.6f), new Vector3(0.6f, 0.03f, 0.02f), Tint.Frost).Box(new Vector3(x, 1.4f, -0.6f), new Vector3(0.6f, 0.03f, 0.02f), Tint.Frost)
                    .Round(new Vector3(x - Mathf.Sign(x) * 0.27f, 1.12f, -0.62f), new Vector3(0.05f, 0.6f, 0.06f), Tint.SteelDark, 0.02f);
            return s.Snow(new Vector3(0f, 2.24f, -0.61f), 0.26f, Tint.White, Quaternion.Euler(-90f, 0f, 0f)).Snow(new Vector3(-0.39f, 1.1f, -0.61f), 0.3f, Tint.White, Quaternion.Euler(-90f, 0f, 0f)).Snow(new Vector3(0.39f, 1.1f, -0.61f), 0.3f, Tint.White, Quaternion.Euler(-90f, 0f, 0f));
        }

        static IdeaShapes Oven()
        {
            var s = Ledges(Tint.Peach, Tint.RedDeep, Tint.OrangeDeep);
            s.Round(new Vector3(0f, 1f, 0.05f), new Vector3(1.62f, 2f, 1.2f), Tint.Orange, 0.1f)
                .Box(new Vector3(0f, 0.09f, 0.05f), new Vector3(1.66f, 0.18f, 1.24f), Tint.RedDeep)
                .Round(new Vector3(0f, 2.04f, 0.05f), new Vector3(1.7f, 0.2f, 1.28f), Tint.Red, 0.05f)
                .Round(new Vector3(0f, 1.05f, -0.56f), new Vector3(1.24f, 0.95f, 0.08f), Tint.RedDeep, 0.04f)
                .Round(new Vector3(0f, 1.05f, -0.6f), new Vector3(1.02f, 0.73f, 0.05f), Tint.Glow, 0.03f)
                .Round(new Vector3(0f, 1.62f, -0.61f), new Vector3(1.1f, 0.07f, 0.07f), Tint.Steel, 0.03f)
                .Tube(new Vector3(0.45f, 2.1f, 0.25f), 0.13f, 0.13f, 0.45f, 10, Tint.SteelDark).Tube(new Vector3(0.45f, 2.52f, 0.25f), 0.2f, 0.17f, 0.1f, 10, Tint.Steel);
            foreach (var x in new[] { -0.3f, 0f, 0.3f }) s.Ball(new Vector3(x, 0.92f, -0.63f), new Vector3(0.1f, 0.16f, 0.03f), Tint.OrangeDeep, 8);
            return s.Sun(new Vector3(-0.45f, 2.05f, -0.61f), 0.24f, Tint.Yellow, Quaternion.Euler(-90f, 0f, 0f));
        }

        // 기계 양옆 선반: 왼쪽에 넣고 오른쪽에서 꺼낸다
        static IdeaShapes Ledges(Tint body, Tint dark, Tint input)
        {
            var s = new IdeaShapes();
            foreach (var x in new[] { -1.12f, 1.12f }) s.Round(new Vector3(x, 0.36f, 0f), new Vector3(0.68f, 0.72f, 1.24f), body, 0.05f).Box(new Vector3(x, 0.06f, 0f), new Vector3(0.7f, 0.12f, 1.28f), dark).Round(new Vector3(x, 0.75f, 0f), new Vector3(0.74f, 0.1f, 1.32f), Tint.Steel, 0.03f);
            return Mats(s, Top + 0.005f, input, new[] { -1.12f }, new[] { 1.12f });
        }

        internal static IdeaShapes PackTable() => PackTable(Tint.Mint, Tint.GreenDeep, Tint.Teal, new[] { -1.7f, -1.16f, -0.62f, -0.08f }, new[] { 1.14f, 1.7f });

        internal static IdeaShapes PackTable(Tint body, Tint dark, Tint input, float[] inputs, float[] outputs) => Mats(Table(4f, body, dark, Tint.Wood), Top + 0.005f, input, inputs, outputs)
            .Round(new Vector3(0.55f, 0.82f, 0f), new Vector3(0.6f, 0.05f, 1.1f), Tint.Cream, 0.02f)
            .Tube(new Vector3(0.28f, Top, 0.55f), 0.05f, 0.05f, 0.95f, 8, Tint.SteelDark).Tube(new Vector3(0.82f, Top, 0.55f), 0.05f, 0.05f, 0.95f, 8, Tint.SteelDark) // 테이프 문틀
            .Round(new Vector3(0.55f, 1.72f, 0.55f), new Vector3(0.68f, 0.12f, 0.14f), Tint.GreenDeep, 0.03f)
            .Tube(new Vector3(0.42f, 1.48f, 0.55f), 0.16f, 0.16f, 0.26f, 14, Tint.Teal, Quaternion.Euler(0f, 0f, -90f)).Tube(new Vector3(0.41f, 1.48f, 0.55f), 0.07f, 0.07f, 0.28f, 10, Tint.Cream, Quaternion.Euler(0f, 0f, -90f))
            .Round(new Vector3(0f, 0.36f, -0.63f), new Vector3(3.4f, 0.34f, 0.04f), Tint.Green, 0.015f);

        static IdeaShapes GiftTable() => Mats(Table(3f, Tint.Pink, Tint.PurpleDeep, Tint.White), Top + 0.005f, Tint.Purple, new[] { -1.15f, -0.58f }, new[] { 1.12f })
            .Round(new Vector3(0.1f, 0.82f, 0f), new Vector3(0.62f, 0.05f, 1.1f), Tint.PinkDeep, 0.02f)
            .Tube(new Vector3(-1.4f, Top, 0.6f), 0.045f, 0.045f, 0.9f, 8, Tint.SteelDark).Tube(new Vector3(1.4f, Top, 0.6f), 0.045f, 0.045f, 0.9f, 8, Tint.SteelDark)
            .Tube(new Vector3(-1.42f, 1.62f, 0.6f), 0.035f, 0.035f, 2.84f, 8, Tint.Steel, Quaternion.Euler(0f, 0f, -90f))
            .Tube(new Vector3(-1.05f, 1.62f, 0.6f), 0.17f, 0.17f, 0.4f, 14, Tint.Gold, Quaternion.Euler(0f, 0f, -90f)).Tube(new Vector3(-0.2f, 1.62f, 0.6f), 0.17f, 0.17f, 0.4f, 14, Tint.Red, Quaternion.Euler(0f, 0f, -90f)).Tube(new Vector3(0.65f, 1.62f, 0.6f), 0.17f, 0.17f, 0.4f, 14, Tint.Teal, Quaternion.Euler(0f, 0f, -90f))
            .Bow(new Vector3(0f, 0.36f, -0.66f), 0.34f, Tint.Gold, Tint.GoldDeep);

        public static GameObject Station(StationSpec spec, Material material)
        {
            var root = Bench(spec, material);
            Id(root, spec.Id);
            Seat(root, StaffRole.Fresh);
            return SavePrefab(root, $"{PrefabFolder}/{spec.Id}.prefab");
        }

        /// <summary>작업대 하나 (배치 ID · 알바 자리 없이) — 성 맵 작업대도 이것으로 만든다 (`WebModels.Bench`).</summary>
        internal static GameObject Bench(StationSpec spec, Material material)
        {
            var root = new GameObject(spec.Id);
            var model = Model("Model", spec.Shape.Save(spec.Id), material, root.transform);
            var body = root.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 0.8f, 0f);
            body.size = new Vector3(spec.Body.x, 1.6f, spec.Body.y);

            var station = root.AddComponent<Workstation>();
            var input = Zone<StationInputZone>(root.transform, "InputZone", new Vector3(0f, 0f, -1.75f), new Vector2(spec.Body.x, 2f), new[] { (new Vector3(-0.7f, 0f, 0.1f), 0f), (new Vector3(0.7f, 0f, 0.1f), 0f) });
            var output = Zone<StationOutputZone>(root.transform, "OutputZone", new Vector3(spec.Body.x * 0.5f + 1f, 0f, 0f), new Vector2(2f, 1.5f), new[] { (Vector3.zero, 270f) });
            BuildKit.SetRef(input, "station", station);
            BuildKit.SetRef(output, "station", station);

            var so = new SerializedObject(station);
            so.FindProperty("kind").intValue = (int)spec.Kind;
            so.FindProperty("inputZone").objectReferenceValue = input;
            so.FindProperty("outputZone").objectReferenceValue = output;
            Roots(so.FindProperty("inputRoots"), "In", spec.Inputs);
            Roots(so.FindProperty("outputRoots"), "Out", spec.Outputs);
            so.FindProperty("workPoint").objectReferenceValue = Point("Work", new Vector3(spec.Work, Top + 0.05f, 0f));
            so.FindProperty("shaker").objectReferenceValue = model.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;

            void Roots(SerializedProperty list, string name, float[] xs)
            {
                list.arraySize = xs.Length;
                for (var i = 0; i < xs.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = Point($"{name}_{i}", new Vector3(xs[i], Top + 0.02f, 0f));
            }

            Transform Point(string name, Vector3 at)
            {
                var point = new GameObject(name).transform;
                point.SetParent(root.transform, false);
                point.localPosition = at;
                return point;
            }
        }

        // ── 교육장 ─────────────────────────────

        public static GameObject Training(Material material)
        {
            var root = new GameObject("TrainingRoom");
            Id(root, "TrainingRoom");
            var shape = new IdeaShapes()
                .Round(new Vector3(0f, 0.02f, 0f), new Vector3(6f, 0.05f, 5f), Tint.Purple, 0.02f)
                .Round(new Vector3(0f, 0.035f, 0f), new Vector3(5.6f, 0.05f, 4.6f), Tint.Cream, 0.02f)
                .Round(new Vector3(0f, 1.35f, 2.25f), new Vector3(3.8f, 1.6f, 0.12f), Tint.WoodDark, 0.04f) // 칠판
                .Round(new Vector3(0f, 1.35f, 2.19f), new Vector3(3.56f, 1.36f, 0.06f), Tint.GreenDeep, 0.02f)
                .Tube(new Vector3(-1.5f, 0f, 2.25f), 0.05f, 0.05f, 0.7f, 8, Tint.WoodDark).Tube(new Vector3(1.5f, 0f, 2.25f), 0.05f, 0.05f, 0.7f, 8, Tint.WoodDark)
                .Box(new Vector3(-1.2f, 1.7f, 2.15f), new Vector3(0.7f, 0.05f, 0.02f), Tint.White).Box(new Vector3(-1.3f, 1.55f, 2.15f), new Vector3(0.5f, 0.05f, 0.02f), Tint.White)
                .Box(new Vector3(0f, 0.8f, 2.15f), new Vector3(2.7f, 0.16f, 0.03f), Tint.Ink);
            foreach (var x in new[] { -1.8f, -0.6f, 0.6f, 1.8f })
                shape.Tube(new Vector3(x, 0.05f, -1.35f), 0.24f, 0.24f, 0.3f, 12, Tint.PinkDeep).Tube(new Vector3(x, 0.35f, -1.35f), 0.29f, 0.29f, 0.08f, 12, Tint.Pink);
            Model("Model", shape.Save("TrainingRoom"), material, root.transform);
            var board = root.AddComponent<BoxCollider>();
            board.center = new Vector3(0f, 1f, 2.25f);
            board.size = new Vector3(3.8f, 2f, 0.3f);

            var room = root.AddComponent<TrainingRoom>();
            var so = new SerializedObject(room);
            Seats(so.FindProperty("teacherSeats"), "Teacher", new[] { new Vector3(-0.9f, 0f, 1.2f), new Vector3(0.9f, 0f, 1.2f) }, 180f);
            Seats(so.FindProperty("studentSeats"), "Student", new[] { new Vector3(-1.8f, 0f, -1.35f), new Vector3(-0.6f, 0f, -1.35f), new Vector3(0.6f, 0f, -1.35f), new Vector3(1.8f, 0f, -1.35f) }, 0f);
            var bar = new GameObject("Bar").transform; // 왼쪽 끝 기준으로 늘어난다
            bar.SetParent(root.transform, false);
            bar.localPosition = new Vector3(-1.32f, 0.8f, 2.12f);
            Model("Fill", new IdeaShapes().Box(new Vector3(1.32f, 0f, 0f), new Vector3(2.64f, 0.11f, 0.02f), Tint.Yellow).Save("TrainingBar"), material, bar);
            so.FindProperty("progressBar").objectReferenceValue = bar;
            so.FindProperty("label").objectReferenceValue = BuildKit.BillboardLabel(root.transform, "교육장", new Vector3(0f, 2.7f, 2.2f), 4.2f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab(root, $"{PrefabFolder}/TrainingRoom.prefab");

            void Seats(SerializedProperty list, string name, Vector3[] at, float yaw)
            {
                list.arraySize = at.Length;
                for (var i = 0; i < at.Length; i++)
                {
                    var seat = new GameObject($"{name}_{i + 1}").transform;
                    seat.SetParent(root.transform, false);
                    seat.SetLocalPositionAndRotation(at[i], Quaternion.Euler(0f, yaw, 0f));
                    list.GetArrayElementAtIndex(i).objectReferenceValue = seat;
                }
            }
        }

        // ── 상차장 · 트럭 ─────────────────────────────

        /// <summary>파랑 상차장을 그대로 쓰고 카탈로그 id만 바꾼 프리팹.</summary>
        public static GameObject Dock(string id)
        {
            var root = PrefabUtility.LoadPrefabContents("Assets/Prefabs/Objects/LoadDock_Blue.prefab");
            root.name = id;
            Id(root, id);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, Prepare($"{PrefabFolder}/{id}.prefab"));
            PrefabUtility.UnloadPrefabContents(root);
            return saved;
        }

        /// <summary>트럭 모델 색 바꾼 사본: 재질마다 색을 곱한 것을 만든다.</summary>
        public static GameObject Truck(string name, string source, Color tint)
        {
            var root = PrefabUtility.LoadPrefabContents(source);
            Directory.CreateDirectory($"{IdeaShapes.Folder}/Trucks");
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || !materials[i].HasProperty("_BaseColor")) continue;
                    var path = $"{IdeaShapes.Folder}/Trucks/{name}_{materials[i].name}.mat";
                    var copy = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (copy == null)
                    {
                        copy = new Material(materials[i]);
                        AssetDatabase.CreateAsset(copy, path);
                    }
                    copy.SetColor("_BaseColor", materials[i].GetColor("_BaseColor") * tint);
                    EditorUtility.SetDirty(copy);
                    materials[i] = copy;
                }
                renderer.sharedMaterials = materials;
            }
            var saved = PrefabUtility.SaveAsPrefabAsset(root, Prepare($"{PrefabFolder}/{name}.prefab"));
            PrefabUtility.UnloadPrefabContents(root);
            return saved;
        }

        // ── 공용 ─────────────────────────────

        internal static GameObject Model(string name, Mesh mesh, Material material, Transform parent)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            if (parent != null) go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        internal static T Zone<T>(Transform parent, string name, Vector3 at, Vector2 size, (Vector3 at, float yaw)[] slots) where T : InteractionZone
        {
            var zone = BuildKit.Zone<T>(parent, name, at, size, Color.white, Color.white, null);
            for (var i = 0; i < slots.Length; i++)
            {
                var slot = new GameObject($"WorkSlot_{i + 1}", typeof(WorkSlot)).transform;
                slot.SetParent(zone.transform, false);
                slot.SetLocalPositionAndRotation(slots[i].at, Quaternion.Euler(0f, slots[i].yaw, 0f));
            }
            return zone;
        }

        internal static void Id(GameObject root, string id)
        {
            var placed = root.TryGetComponent<PlacedObject>(out var found) ? found : root.AddComponent<PlacedObject>();
            var so = new SerializedObject(placed);
            so.FindProperty("id").stringValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Seat(GameObject root, StaffRole role)
        {
            var so = new SerializedObject(root.AddComponent<StaffSeat>());
            so.FindProperty("role").intValue = (int)role;
            so.FindProperty("count").intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static string Prepare(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            return path;
        }

        internal static GameObject SavePrefab(GameObject root, string path)
        {
            var saved = PrefabUtility.SaveAsPrefabAsset(root, Prepare(path));
            Object.DestroyImmediate(root);
            return saved;
        }
    }
}
