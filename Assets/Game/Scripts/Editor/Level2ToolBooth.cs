using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Второй уровень: касса на перроне (в конце, за навесом) и поезд, который за игроком приезжает.
//  - будка: тёмно-зелёный киоск с кремовой отделкой, окошко к началу перрона, прилавок, рольставня в коробе,
//    вывеска «КАССА», лампа внутри; до победы над Свинтусом пусто, на прилавке -- «ЗАКРЫТО»;
//  - в окошке -- Jolygolf (фото npc/Jolygolf/jolygolf.png, подпись с картинки стёрта), разговор -- Npc_Jolygolf
//    по «диалог.docx» (таблица «Jollgolf»); логику ведёт TicketBooth;
//  - поезд (паровоз с тендером и вагон «ОТСЮДА ТУДА») спрятан в камине (вагоны -- за стеной); по слову кассира
//    выезжает из камина и тормозит у перрона дверью вагона у кассы (TrainDoorZ); игрок заходит в дверь -- поезд уходит
//    на юг, переход в коридор с котом (Lvl2_Corridor), оттуда -- дверь на третий уровень. Поезд целиком -- один
//    коллайдер-коробка: сквозь стоящий вагон не пройти, в дверь -- упираешься и садишься.
// Пересобрать только это -- задача lvl2booth / Level2Tool.ApplyBoothOnly.
public static partial class Level2Tool
{
    public const string BoothRoot = "Ticket Booth";
    public const string JolygolfTex = "Assets/Game/Assets/npc/Jolygolf/jolygolf.png";
    public const string JolygolfDialoguePath = "Assets/Game/Assets/Dialogues/Npc_Jolygolf.asset";
    public const string JolygolfSlamFlag = "jolygolf_slam", JolygolfTrainFlag = "jolygolf_train";
    public static readonly Vector3 BoothSpot = new Vector3(-1.9f, PlatformTop, 32.6f);   // середина пола; окошко -- к -Z
    public const float BoothW = 2.2f, BoothD = 1.6f, BoothH = 2.6f;
    public const float BoothWindowW = 1.2f, BoothWindowY0 = 1.05f, BoothWindowH = 1.05f;
    public const float TrainStartZ = FireZ + 1f, TrainEndZ = -75f;  // нос поезда: в камине (ждёт) / далеко на юге в тумане
    public const float TrainDoorZ = 29f;                             // поезд встаёт так, что дверь вагона -- здесь (у кассы)

    public static Vector3 BoothWindowCenter => BoothSpot + new Vector3(0f, BoothWindowY0 + BoothWindowH * 0.5f, -BoothD * 0.5f);

    public static void ApplyBoothOnly()
    {
        ApplyPart(BoothRoot, BuildBooth);
        Debug.Log("[BeerAndDragon] Второй уровень: касса Jolygolf и поезд -- " + LevelExitTool.Level2Path);
    }

    static void BuildBooth(Transform root)
    {
        Material paint = Mat("BoothPaint", new Color(0.13f, 0.3f, 0.24f), 0.35f);
        Material trim = Mat("BoothTrim", new Color(0.86f, 0.8f, 0.64f), 0.3f);
        Material roof = Mat("BoothRoof", new Color(0.11f, 0.09f, 0.09f), 0.3f);
        Material metal = Mat("BoothShutter", new Color(0.55f, 0.57f, 0.6f), 0.55f);
        Material board = Mat("SignBoard", new Color(0.08f, 0.2f, 0.35f), 0.2f);
        Material plate = Mat("BoothPlate", new Color(0.93f, 0.9f, 0.82f), 0.2f);

        var b = Group(root, "Booth", BoothSpot);
        float w = BoothW, d = BoothD, h = BoothH, fz = -d * 0.5f + 0.04f;
        float wy0 = BoothWindowY0, wy1 = BoothWindowY0 + BoothWindowH, wx = BoothWindowW * 0.5f, wyc = (wy0 + wy1) * 0.5f;
        Block(b, "Plinth", new Vector3(0f, 0.075f, 0f), new Vector3(w + 0.1f, 0.15f, d + 0.1f), trim);
        Block(b, "Back", new Vector3(0f, (0.15f + h) * 0.5f, d * 0.5f - 0.04f), new Vector3(w, h - 0.15f, 0.08f), paint);
        foreach (float sx in new[] { -1f, 1f })
            Block(b, sx < 0f ? "SideL" : "SideR", new Vector3(sx * (w * 0.5f - 0.04f), (0.15f + h) * 0.5f, 0f), new Vector3(0.08f, h - 0.15f, d), paint);
        // перед: под окошком, над ним и по бокам -- проём окошка открыт
        Block(b, "FrontLow", new Vector3(0f, (0.15f + wy0) * 0.5f, fz), new Vector3(w, wy0 - 0.15f, 0.08f), paint);
        Block(b, "FrontHigh", new Vector3(0f, (wy1 + h) * 0.5f, fz), new Vector3(w, h - wy1, 0.08f), paint);
        foreach (float sx in new[] { -1f, 1f })
            Block(b, sx < 0f ? "FrontL" : "FrontR", new Vector3(sx * (wx + (w * 0.5f - wx) * 0.5f), wyc, fz), new Vector3(w * 0.5f - wx, BoothWindowH, 0.08f), paint);
        Frame(b, "WindowFrame", new Vector3(0f, wyc, fz - 0.05f), new Vector2(BoothWindowW + 0.12f, BoothWindowH + 0.12f), 0.06f, trim);
        Block(b, "Counter", new Vector3(0f, wy0 - 0.03f, fz - 0.2f), new Vector3(BoothWindowW + 0.3f, 0.05f, 0.4f), trim);
        Block(b, "CounterIn", new Vector3(0f, wy0 - 0.02f, fz + 0.25f), new Vector3(BoothWindowW, 0.05f, 0.45f), trim, false);
        // поясок понизу и крыша со свесом
        Block(b, "Band", new Vector3(0f, 0.45f, fz - 0.05f), new Vector3(w + 0.02f, 0.06f, 0.03f), trim, false);
        Block(b, "Roof", new Vector3(0f, h + 0.08f, -0.08f), new Vector3(w + 0.4f, 0.16f, d + 0.5f), roof);
        Block(b, "Cornice", new Vector3(0f, h - 0.03f, fz - 0.06f), new Vector3(w + 0.2f, 0.08f, 0.08f), trim, false);
        var sign = Group(b, "Sign", new Vector3(0f, h + 0.38f, fz + 0.1f));
        Block(sign, "Board", Vector3.zero, new Vector3(1.5f, 0.42f, 0.06f), board, false);
        Label(sign, "Text", "КАССА", new Vector3(0f, 0f, -0.04f), 0.07f, new Color(1f, 0.92f, 0.6f));
        foreach (float sx in new[] { -0.6f, 0.6f })
            Block(sign, "Post", new Vector3(sx, -0.3f, 0f), new Vector3(0.04f, 0.2f, 0.04f), roof, false);

        // рольставня: короб над окошком, полотно с рёбрами (свёрнуто -- узкая полоска под коробом)
        Block(b, "ShutterBox", new Vector3(0f, wy1 + 0.09f, fz - 0.11f), new Vector3(BoothWindowW + 0.2f, 0.18f, 0.18f), metal, false);
        var shutter = Block(b, "Shutter", new Vector3(0f, wyc, fz - 0.12f), new Vector3(BoothWindowW + 0.04f, BoothWindowH, 0.025f), metal, false);
        for (int i = 0; i < 8; i++)
            Block(shutter.transform, "Rib", new Vector3(0f, -0.5f + (i + 0.5f) / 8f, -0.6f), new Vector3(1f, 0.05f, 1f), metal, false);

        // табличка «ЗАКРЫТО» -- пока в будке никого
        var closed = Group(b, "ClosedSign", new Vector3(0f, wy0 + 0.13f, fz - 0.12f));
        Block(closed, "Plate", Vector3.zero, new Vector3(0.9f, 0.24f, 0.02f), plate, false);
        Label(closed, "Text", "ЗАКРЫТО", new Vector3(0f, 0f, -0.015f), 0.025f, new Color(0.75f, 0.08f, 0.06f));

        // лампа внутри
        Sphere(b, "Bulb", new Vector3(0f, h - 0.22f, 0.1f), 0.14f, Unlit("Bulb", new Color(1f, 0.85f, 0.55f)));
        var lamp = new GameObject("BoothLight").AddComponent<Light>();
        lamp.transform.SetParent(b, false);
        lamp.transform.localPosition = new Vector3(0f, h - 0.4f, -0.1f);
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, 0.82f, 0.55f);
        lamp.range = 3.2f;
        lamp.intensity = 1.6f;

        // Jolygolf в окошке: НПС (DialogueNpc без картинки-спрайта: фото не поворачивается) + касса
        Dialogue dlg = EnsureDocDialogue(JolygolfDialoguePath, FillJolygolfDialogue, x => x.Find("6") == null || x.speaker != "Jolygolf");
        var npcGo = new GameObject("Jolygolf");
        npcGo.transform.SetParent(b, false);
        npcGo.transform.localPosition = new Vector3(0f, wyc, fz + 0.32f);
        var npc = npcGo.AddComponent<DialogueNpc>();
        npc.dialogue = dlg;
        npc.voicePitch = 0.9f;
        npc.talkDistance = 3.4f;
        npc.promptText = "[E] Поговорить с Jolygolf";
        npc.screamText = "КАССА ЗАКРЫТА!!!";
        var clerk = Prim(PrimitiveType.Quad, npcGo.transform, "Photo", Vector3.zero, new Vector3(BoothWindowW + 0.08f, (BoothWindowW + 0.08f) * 606f / 695f, 1f), JolygolfMaterial(), false);
        clerk.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        Transform train = BuildArrivingTrain(root);
        var booth = npcGo.AddComponent<TicketBooth>();
        booth.npc = npc;
        booth.clerk = clerk.GetComponent<Renderer>();
        booth.closedSign = closed.gameObject;
        booth.lamp = lamp;
        booth.shutter = shutter.transform;
        booth.requiredFlag = BossFlag;
        booth.slamFlag = JolygolfSlamFlag;
        booth.trainFlag = JolygolfTrainFlag;
        booth.doneKey = CorridorReturn.DefaultDoneKey;
        booth.targetScene = CorridorTool.SceneName;
        booth.train = train;
        booth.trainFrom = new Vector3(TrackX, 0f, TrainStartZ);
        booth.trainTo = new Vector3(TrackX, 0f, TrainEndZ);
        booth.door = train.Find("Carriage/Door");
        booth.trainStop = new Vector3(TrackX, 0f, TrainDoorZ - (booth.door.position.z - train.position.z));
        train.gameObject.SetActive(false);
    }

    static Material JolygolfMaterial()
    {
        var imp = AssetImporter.GetAtPath(JolygolfTex) as TextureImporter;
        if (imp != null && (imp.wrapMode != TextureWrapMode.Clamp || imp.npotScale != TextureImporterNPOTScale.None))
        {
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(JolygolfTex);
        if (tex == null) Debug.LogWarning("[BeerAndDragon] Нет фото Jolygolf: " + JolygolfTex);
        Material m = Tex("Jolygolf", tex, Vector2.one, 0f, true);
        m.SetColor("_BaseColor", new Color(0.86f, 0.84f, 0.8f));    // в будке темнее, чем на улице
        EditorUtility.SetDirty(m);
        return m;
    }

    // Паровоз с тендером и вагон; нос -- в -Z (выезжает из камина к перрону), всё без коллайдеров
    static Transform BuildArrivingTrain(Transform root)
    {
        Material body = Mat("LocoBlack", new Color(0.05f, 0.05f, 0.055f), 0.55f);
        Material red = Mat("LocoRed", new Color(0.45f, 0.06f, 0.05f), 0.4f);
        Material steel = Sbs("LocoSteel", "metal_grey", new Color(0.6f, 0.6f, 0.62f), 0.7f, 1f);
        Material brass = Mat("Brass", new Color(0.62f, 0.48f, 0.22f), 0.7f);
        Material lampM = Unlit("Headlight", new Color(1f, 0.95f, 0.75f));
        Material green = Mat("CarriageGreen", new Color(0.12f, 0.33f, 0.2f), 0.45f);
        Material carRoof = Mat("CarriageRoof", new Color(0.2f, 0.2f, 0.22f), 0.3f);
        Material window = Unlit("CarriageWindow", new Color(1f, 0.78f, 0.42f));
        Material door = Unlit("CarriageDoor", new Color(NeonYellow.r * 1.6f, NeonYellow.g * 1.6f, NeonYellow.b * 1.6f));

        var t = Group(root, "Arriving Train", new Vector3(TrackX, 0f, TrainStartZ));
        t.localRotation = Quaternion.Euler(0f, 180f, 0f);              // строим носом в +Z местных -- разворот к югу
        var hull = t.gameObject.AddComponent<BoxCollider>();            // весь поезд -- одна коробка (сквозь не пройти)
        hull.center = new Vector3(0f, 2.3f, -12.1f);
        hull.size = new Vector3(2.8f, 4.2f, 24.6f);
        Quaternion along = Quaternion.Euler(90f, 0f, 0f), across = Quaternion.Euler(0f, 0f, 90f);
        float r = 1.05f;
        Cyl(t, "Boiler", new Vector3(0f, 2.45f, -3.85f), new Vector3(r * 2f, 3.5f, r * 2f), body, false).transform.localRotation = along;
        Cyl(t, "Smokebox", new Vector3(0f, 2.45f, -0.45f), new Vector3(r * 2.1f, 0.4f, r * 2.1f), body, false).transform.localRotation = along;
        Cyl(t, "SmokeboxDoor", new Vector3(0f, 2.45f, -0.03f), new Vector3(r * 1.6f, 0.04f, r * 1.6f), steel, false).transform.localRotation = along;
        Cyl(t, "Chimney", new Vector3(0f, 3.95f, -0.8f), new Vector3(0.55f, 0.6f, 0.55f), body, false);
        Cyl(t, "ChimneyLip", new Vector3(0f, 4.6f, -0.8f), new Vector3(0.75f, 0.08f, 0.75f), body, false);
        Cyl(t, "Dome", new Vector3(0f, 3.6f, -3.4f), new Vector3(0.8f, 0.3f, 0.8f), brass, false);
        Sphere(t, "DomeTop", new Vector3(0f, 3.85f, -3.4f), 0.8f, brass);
        Block(t, "Frame", new Vector3(0f, 1.05f, -4.4f), new Vector3(1.9f, 0.5f, 9f), body, false);
        Block(t, "BufferBeam", new Vector3(0f, 1.05f, 0.3f), new Vector3(2.6f, 0.55f, 0.25f), red, false);
        Block(t, "Cowcatcher", new Vector3(0f, 0.45f, 0.55f), new Vector3(2.2f, 0.5f, 0.5f), steel, false);
        foreach (float sx in new[] { -1f, 1f })
        {
            Cyl(t, "Buffer", new Vector3(sx * 0.85f, 1.05f, 0.6f), new Vector3(0.36f, 0.25f, 0.36f), steel, false).transform.localRotation = along;
            foreach (float wz in new[] { -1.6f, -3.4f, -5.2f })
                Cyl(t, "Wheel", new Vector3(sx * 1.08f, 0.95f, wz), new Vector3(1.6f, 0.08f, 1.6f), red, false).transform.localRotation = across;
            Block(t, "Rod", new Vector3(sx * 1.2f, 0.95f, -3.4f), new Vector3(0.06f, 0.12f, 3.8f), steel, false);
            foreach (float wz in new[] { -9.6f, -11.2f })
                Cyl(t, "TenderWheel", new Vector3(sx * 1.08f, 0.6f, wz), new Vector3(1f, 0.08f, 1f), red, false).transform.localRotation = across;
        }
        Block(t, "Cab", new Vector3(0f, 2.6f, -8.1f), new Vector3(2.6f, 2.6f, 2.2f), body, false);
        Block(t, "CabRoof", new Vector3(0f, 4f, -8.1f), new Vector3(2.9f, 0.15f, 2.6f), body, false);
        Block(t, "Tender", new Vector3(0f, 1.9f, -10.4f), new Vector3(2.5f, 1.8f, 2.6f), body, false);
        Block(t, "TenderTrim", new Vector3(0f, 2.85f, -10.4f), new Vector3(2.6f, 0.1f, 2.7f), red, false);
        Cyl(t, "Lamp", new Vector3(0f, 3.75f, 0.1f), new Vector3(0.45f, 0.2f, 0.45f), body, false).transform.localRotation = along;
        Sphere(t, "LampGlass", new Vector3(0f, 3.75f, 0.3f), 0.3f, lampM);
        var head = new GameObject("Headlight").AddComponent<Light>();
        head.transform.SetParent(t, false);
        head.transform.localPosition = new Vector3(0f, 3.75f, 0.5f);
        head.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
        head.type = LightType.Spot;
        head.spotAngle = 38f;
        head.range = 40f;
        head.intensity = 6f;
        head.color = new Color(1f, 0.92f, 0.75f);

        // вагон: зелёный, горящие окна, открытая дверь со стороны перрона (местная +X -- после разворота -X мира) светится
        Block(t, "Coupler", new Vector3(0f, 1.05f, -12.2f), new Vector3(0.3f, 0.3f, 0.9f), steel, false);
        var car = Group(t, "Carriage", new Vector3(0f, 0f, -18.4f));
        float len = 11.6f;
        Block(car, "Body", new Vector3(0f, 2.4f, 0f), new Vector3(2.8f, 2.6f, len), green, false);
        Block(car, "Roof", new Vector3(0f, 3.85f, 0f), new Vector3(2.95f, 0.3f, len + 0.2f), carRoof, false);
        Block(car, "Underframe", new Vector3(0f, 0.95f, 0f), new Vector3(2.2f, 0.4f, len - 0.6f), body, false);
        foreach (float sx in new[] { -1f, 1f })
        {
            foreach (float wz in new[] { -4.6f, -3.4f, 3.4f, 4.6f })
                Cyl(car, "Wheel", new Vector3(sx * 1.08f, 0.55f, wz), new Vector3(0.9f, 0.08f, 0.9f), red, false).transform.localRotation = across;
            foreach (float wz in new[] { -4.3f, -2.6f, -0.9f, 2.6f, 4.3f })
                Block(car, "Window", new Vector3(sx * 1.41f, 2.75f, wz), new Vector3(0.02f, 0.8f, 1.1f), window, false);
            Block(car, "Stripe", new Vector3(sx * 1.41f, 1.75f, 0f), new Vector3(0.02f, 0.08f, len - 0.2f), brass, false);
            var label = Label(car, sx < 0f ? "NameL" : "NameR", "ОТСЮДА ТУДА", new Vector3(sx * 1.42f, 3.4f, -2.2f), 0.06f, new Color(1f, 0.88f, 0.5f));
            label.transform.localRotation = Quaternion.Euler(0f, sx < 0f ? 90f : -90f, 0f);
        }
        Block(car, "Door", new Vector3(1.415f, 2.15f, 0.85f), new Vector3(0.02f, 2f, 0.95f), door, false);
        Block(car, "Step", new Vector3(1.55f, 0.75f, 0.85f), new Vector3(0.35f, 0.08f, 1f), steel, false);
        var inside = new GameObject("CarriageLight").AddComponent<Light>();
        inside.transform.SetParent(car, false);
        inside.transform.localPosition = new Vector3(2f, 2.4f, 0.85f);
        inside.type = LightType.Point;
        inside.color = new Color(1f, 0.85f, 0.5f);
        inside.range = 5f;
        inside.intensity = 2f;
        return t;
    }

    // «Jollgolf» из «диалог.docx». Исправлено: «прямой» -> «прямо», «НЕПРАВЛЬНО» -> «НЕПРАВИЛЬНО», номера у ответов убраны
    // (окно нумерует само). «Прибытие поезда и переход на уровень 3» -- флаг JolygolfTrainFlag (поезд везёт в коридор
    // с котом, оттуда -- на третий уровень); «Громко хлопает своей будкой» -- JolygolfSlamFlag после «НЕПРАВИЛЬНО».
    public static void FillJolygolfDialogue(Dialogue d)
    {
        d.speaker = "Jolygolf";
        d.lines = new List<Dialogue.Line>
        {
            NpcSetupTool.Line("1", "Куда вам не надо?", null, ("Оттуда сюда", "2"), ("Отсюда туда", "3"), ("Чего?", "4")),
            NpcSetupTool.Line("2", "Ваш поезд отсюда туда прибывает прямо сейчас.", ""),
            NpcSetupTool.Line("3", "НЕПРАВИЛЬНО!", ""),
            NpcSetupTool.Line("4", "Чего, чего. Куда вам не надо?", null, ("Оттуда сюда", "2"), ("Отсюда туда", "3"), ("Я не понимаю", "5")),
            NpcSetupTool.Line("5", "Понятно. Турист, видимо. Тебе на уровень 3?", null, ("Да", "6")),
            NpcSetupTool.Line("6", "Твой поезд прибывает прямо сейчас, садись на него.", ""),
        };
        d.Find("2").setFlag = JolygolfTrainFlag;
        d.Find("6").setFlag = JolygolfTrainFlag;
        d.Find("3").setFlag = JolygolfSlamFlag;
    }
}
