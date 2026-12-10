using NUnit.Framework;
using UnityEngine;

// Второй уровень: туман растворяется, пока игрок внутри пятна, и возвращается, когда он вышел; на перроне первым встречает Тесерик; туман у края уровня.
public class Level2Tests
{
    private GameObject go;
    private FogPatch fog;

    [SetUp]
    public void SetUp()
    {
        go = new GameObject("fog", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.position = new Vector3(0f, 0f, 10f);
        fog = go.AddComponent<FogPatch>();
        fog.size = new Vector2(10f, 6f);
        fog.density = 0.5f;
        fog.Rebuild();
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(go);

    [Test]
    public void Puffs_FillThePatch()
    {
        Assert.AreEqual(30, fog.PuffCount);
        Mesh m = go.GetComponent<MeshFilter>().sharedMesh;
        Assert.AreEqual(30 * 4, m.vertexCount);
        foreach (Vector3 v in m.vertices)
        {
            Assert.LessOrEqual(Mathf.Abs(v.x), 5f);
            Assert.LessOrEqual(Mathf.Abs(v.z), 3f);
            Assert.That(v.y, Is.InRange(fog.height.x, fog.height.y));
        }
    }

    [Test]
    public void Inside_UsesTheRectangleWithMargin()
    {
        Assert.IsTrue(fog.Inside(new Vector3(4.9f, 1.7f, 12.9f)));
        Assert.IsTrue(fog.Inside(new Vector3(5.4f, 0f, 10f)), "в пределах запаса");
        Assert.IsFalse(fog.Inside(new Vector3(0f, 0f, 14f)));
        Assert.IsFalse(fog.Inside(new Vector3(-6f, 0f, 10f)));
    }

    [Test]
    public void Fog_DissolvesInside_AndComesBackOutside()
    {
        Vector3 inside = new Vector3(0f, 0.9f, 9f), outside = new Vector3(0f, 0.9f, 0f);
        Assert.AreEqual(0f, fog.Clear);
        Assert.AreEqual(0f, fog.ClearRadius, "пока игрок не заходил -- туман весь");
        fog.Tick(inside, fog.clearTime * 0.5f);
        Assert.That(fog.Clear, Is.InRange(0.4f, 0.6f), "растворяется постепенно");
        float half = fog.ClearRadius;
        fog.Tick(inside, fog.clearTime);
        Assert.AreEqual(1f, fog.Clear);
        Assert.Greater(fog.ClearRadius, half);
        Assert.GreaterOrEqual(fog.ClearRadius, fog.size.magnitude, "растворился на всё пятно");
        fog.Tick(outside, fog.returnTime * 0.5f);
        Assert.That(fog.Clear, Is.InRange(0.4f, 0.6f), "возвращается постепенно");
        fog.Tick(outside, fog.returnTime);
        Assert.AreEqual(0f, fog.Clear, "вышел -- туман вернулся");
    }

    [Test]
    public void Layout_TesserikFirst_HouseFarOnTheHill()
    {
        Vector3 t = Level2Tool.TesserikSpot;
        Assert.That(t.z, Is.InRange(2.5f, 7f), "Тесерик -- прямо перед игроком при появлении");
        Assert.Less(Mathf.Abs(t.x), 1.5f, "в центре взгляда");
        Assert.AreEqual(Level2Tool.PlatformTop, t.y, 0.01f, "стоит на перроне");
        Assert.Greater(Level2Tool.TrackX - Level2Tool.Gauge * 0.5f, Level2Tool.PlatformX1, "рельсы -- вдоль края перрона");
        Assert.Greater(Level2Tool.FireZ, Level2Tool.PlatformZ1, "камин-тоннель -- за концом перрона");
        Vector3 house = Level2Tool.HouseSpot;
        Assert.Greater(Vector2.Distance(new Vector2(house.x, house.z), new Vector2(0f, Level2Tool.PathZ)), 40f, "дом далеко от вокзала");
        Assert.AreEqual(Level2Tool.HillHeight, house.y, 0.01f, "дом -- на вершине холма");
        Rect a = Level2Tool.Area;
        Assert.IsTrue(a.Contains(new Vector2(house.x - Level2Tool.HillRadius, house.z)), "холм внутри площадки");
        Assert.IsTrue(a.Contains(new Vector2(Level2Tool.TrackX, Level2Tool.WallZ + 14f)), "тоннель внутри площадки");
        Assert.Greater(a.width, 100f, "уровень стал больше");
        Assert.Less(Level2Tool.TracksSouthEnd, 0f, "рельсы уходят за южный край, в туман");
        Assert.IsFalse(Level2Tool.WithTrain, "паровоз пока убран");
    }

    [Test]
    public void Boombox_HugeBuilding_InsideTheArea_ClearOfTheTracks()
    {
        Vector3 c = Level2Tool.BoomboxSpot, size = Level2Tool.BoomboxSize;
        Assert.Greater(size.y, 20f, "огромное здание");
        Rect a = Level2Tool.Area;
        // повёрнута лицом к рельсам: ширина -- вдоль Z, глубина -- вдоль X
        Assert.IsTrue(a.Contains(new Vector2(c.x + size.z * 0.5f, c.z + size.x * 0.5f)), "внутри площадки");
        Assert.IsTrue(a.Contains(new Vector2(c.x - size.z * 0.5f, c.z - size.x * 0.5f)), "внутри площадки");
        Assert.Greater(c.x - size.z * 0.5f, Level2Tool.TrackX + 10f, "не на рельсах");
        Assert.Less(c.z + size.x * 0.5f, Level2Tool.PlatformZ0 - 10f, "к югу от вокзала");
    }

    [Test]
    public void Hill_FlatTop_SmoothSlope_MeetsTheGround()
    {
        Assert.AreEqual(Level2Tool.HillHeight, Level2Tool.HillY(0f), 1e-4f);
        Assert.AreEqual(Level2Tool.HillHeight, Level2Tool.HillY(Level2Tool.HillTopRadius), 1e-4f);
        Assert.AreEqual(0f, Level2Tool.HillY(Level2Tool.HillRadius), 1e-4f);
        float prev = Level2Tool.HillHeight, maxSlope = 0f;
        for (float r = Level2Tool.HillTopRadius; r <= Level2Tool.HillRadius; r += 0.1f)
        {
            float y = Level2Tool.HillY(r);
            Assert.LessOrEqual(y, prev + 1e-4f, "спуск без ступенек вверх");
            maxSlope = Mathf.Max(maxSlope, (prev - y) / 0.1f);
            prev = y;
        }
        Assert.Less(Mathf.Atan(maxSlope) * Mathf.Rad2Deg, 30f, "склон проходимый");
    }

    [Test]
    public void SpriteSheet_FramesGoLeftToRight_TopToBottom_AndLoop()
    {
        Vector4 first = SpriteSheet.FrameST(0, 6, 4);
        Assert.AreEqual(new Vector4(1f / 6f, 0.25f, 0f, 0.75f), first, "первый кадр -- левый верхний");
        Vector4 seventh = SpriteSheet.FrameST(6, 6, 4);
        Assert.AreEqual(0f, seventh.z, 1e-5f);
        Assert.AreEqual(0.5f, seventh.w, 1e-5f, "седьмой -- начало второй строки");
        Vector4 last = SpriteSheet.FrameST(23, 6, 4);
        Assert.AreEqual(5f / 6f, last.z, 1e-5f);
        Assert.AreEqual(0f, last.w, 1e-5f);
        Assert.AreEqual(0, SpriteSheet.FrameAt(0f, 10f, 24));
        Assert.AreEqual(5, SpriteSheet.FrameAt(0.55f, 10f, 24));
        Assert.AreEqual(1, SpriteSheet.FrameAt(2.5f, 10f, 24), "по кругу");
    }

    [Test]
    public void EdgeFog_CoversTheScreen_ThenMovesPlayerTenMetresBack()
    {
        var go = new GameObject("edge");
        try
        {
            var e = go.AddComponent<EdgeFog>();
            e.area = new Rect(-50f, -50f, 100f, 100f);
            Vector2 target;
            Assert.IsFalse(e.Tick(new Vector3(0f, 1f, 0f), 0.5f, out target));
            Assert.AreEqual(0f, e.Cover, "в середине тумана нет");

            var entry = new Vector3(45.5f, 1f, 3f);                       // 4.5 м до восточного края
            Assert.IsFalse(e.Tick(entry, 0.1f, out target));
            Assert.IsTrue(e.Approaching);
            for (int i = 0; i < 20; i++) e.Tick(entry, 0.1f, out target);
            Assert.That(e.Cover, Is.InRange(0.1f, e.approachCover), "подходит -- туман наползает, но не весь");

            var atWall = new Vector3(49.5f, 1f, 6f);                      // упёрся в стену
            bool moved = false;
            for (int i = 0; i < 40 && !moved; i++) moved = e.Tick(atWall, 0.1f, out target);
            Assert.IsTrue(moved, "экран закрылся -- перенос");
            Assert.AreEqual(1f, e.Cover, 1e-4f);
            Assert.AreEqual(entry.x - e.teleportBack, target.x, 1e-3f, "на 10 м вглубь от места, где начал подходить");
            Assert.AreEqual(entry.z, target.y, 1e-3f);

            for (int i = 0; i < 30; i++) e.Tick(new Vector3(target.x, 1f, target.y), 0.1f, out target);
            Assert.AreEqual(0f, e.Cover, "туман рассеялся");
            Assert.AreEqual(1, e.Teleports);
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void EdgeFog_NearestEdgeAndInwardDirection()
    {
        var r = new Rect(-10f, -20f, 20f, 40f);
        Assert.AreEqual(1f, EdgeFog.DistanceToEdge(r, new Vector2(-9f, 0f), out Vector2 n), 1e-4f);
        Assert.AreEqual(Vector2.right, n);
        Assert.AreEqual(2f, EdgeFog.DistanceToEdge(r, new Vector2(0f, 18f), out n), 1e-4f);
        Assert.AreEqual(Vector2.down, n);
        Vector2 t = EdgeFog.TeleportTarget(r, new Vector2(-9f, 0f), Vector2.right, 30f);
        Assert.AreEqual(9f, t.x, 1e-4f, "не дальше противоположного края");
    }

    [Test]
    public void BoxUv_TextureRepeatsByMetres()
    {
        Mesh m = SurfaceTextures.BoxMesh(new Vector3(10f, 3f, 0.2f), 2f);
        Assert.AreEqual(24, m.vertexCount);
        float maxU = 0f, maxV = 0f;
        Vector3[] v = m.vertices, n = m.normals;
        Vector2[] uv = m.uv;
        for (int i = 0; i < 24; i++)
            if (n[i] == Vector3.back) { maxU = Mathf.Max(maxU, uv[i].x); maxV = Mathf.Max(maxV, uv[i].y); }
        Assert.AreEqual(5f, maxU, 1e-3f, "10 м стены / 2 м повтора");
        Assert.AreEqual(1.5f, maxV, 1e-3f, "3 м высоты / 2 м");
        int[] t = m.triangles;
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 fn = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
            Assert.Greater(Vector3.Dot(fn, n[t[i]]), 0f, "грани смотрят наружу");
        }
        Object.DestroyImmediate(m);
    }

    [Test]
    public void TesserikDialogue_FromTheDocument_AllReachable_CameraAndPhotoOnTheRightLines()
    {
        var d = ScriptableObject.CreateInstance<Dialogue>();
        try
        {
            Level2Tool.FillTesserikDialogue(d);
            Assert.AreEqual("Тесерик", d.speaker);
            GameFlags.Clear();
            Assert.AreEqual("1", d.StartLine().id, "начало -- приветствие");
            GameFlags.Set(Level2Tool.BossFlag);
            Assert.AreEqual("14", d.StartLine().id, "победил босса -- «Ты наш герой!»");
            GameFlags.Clear();
            Assert.IsEmpty(d.BrokenLinks(), "все переходы ведут к репликам");
            // от первой реплики достижимы все, и разговор можно закончить
            var seen = new System.Collections.Generic.HashSet<string>();
            var todo = new System.Collections.Generic.Stack<string>();
            todo.Push("1");
            foreach (Dialogue.Line cl in d.lines)
                if (!string.IsNullOrEmpty(cl.condition)) todo.Push(cl.id);        // реплики с условием -- тоже начала
            bool canEnd = false;
            while (todo.Count > 0)
            {
                Dialogue.Line l = d.Find(todo.Pop());
                if (l == null || !seen.Add(l.id)) continue;
                if (l.choices.Count == 0)
                {
                    if (string.IsNullOrEmpty(l.next)) canEnd = true; else todo.Push(l.next);
                }
                foreach (Dialogue.Choice c in l.choices) todo.Push(c.next);
            }
            Assert.AreEqual(d.lines.Count, seen.Count, "все реплики достижимы");
            Assert.IsTrue(canEnd, "«До встречи!» заканчивает разговор");
            foreach (string id in new[] { "3", "4", "5", "6" })
                Assert.AreEqual(Level2Tool.BoomboxShotId, d.Find(id).cameraShot, id + ": камера на здании");
            Assert.IsTrue(string.IsNullOrEmpty(d.Find("7").cameraShot), "после 6-й камера возвращается к Тесерику");
            Assert.IsTrue(string.IsNullOrEmpty(d.Find("2").cameraShot));
            Assert.IsNotNull(d.Find("5").picture, "фотокарточка Свинтуса");
            Assert.AreSame(d.Find("5").picture, d.Find("6").picture, "карточка держится и на 6-й");
            Assert.IsNull(d.Find("7").picture, "после 6-й карточка пропадает");
            Assert.AreEqual("10", d.Find("9").next, "представился -- дальше имя");
            Assert.AreEqual("13", d.Find("8").choices[3].next, "«Спасибо» -- прощание");
        }
        finally { Object.DestroyImmediate(d); }
    }

    [Test]
    public void Entrance_PlayerInsideTheCubeWithReach()
    {
        var b = new Bounds(new Vector3(10f, 1.5f, 0f), new Vector3(1.2f, 3f, 0.3f));
        Assert.IsTrue(SceneEntrance.Inside(b, new Vector3(10f, 1f, 0f), 0.5f), "в кубе");
        Assert.IsTrue(SceneEntrance.Inside(b, new Vector3(10f, 1f, 0.5f), 0.5f), "у самого куба -- тоже вход");
        Assert.IsFalse(SceneEntrance.Inside(b, new Vector3(10f, 1f, 1.2f), 0.5f), "в шаге от куба -- ещё нет");
        Assert.IsFalse(SceneEntrance.Inside(b, new Vector3(13f, 1f, 0f), 0.5f));
    }

    [Test]
    public void Entrance_Neon_GlowingTriggerWithTransition()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            go.name = Level2Tool.EntranceName;
            Level2Tool.Neon(go);
            Assert.IsTrue(go.GetComponent<Collider>().isTrigger, "через вход можно пройти");
            var e = go.GetComponent<SceneEntrance>();
            Assert.IsNotNull(e, "переход на сцену");
            Assert.IsNotNull(e.glow, "неоновый свет");
            Assert.AreEqual(LightType.Point, e.glow.type);
            Color c = go.GetComponent<MeshRenderer>().sharedMaterial.GetColor("_BaseColor");
            Assert.Greater(c.r, 1f, "яркий (HDR) -- светится");
            Assert.Greater(c.g, c.b * 3f, "жёлтый");
            Level2Tool.Neon(go);
            Assert.AreEqual(1, go.GetComponentsInChildren<Light>().Length, "повторно -- без второго света");
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void Harlequin_InFrontOfTheHouse_OnTheHill_OffThePath()
    {
        Vector3 h = Level2Tool.HarlequinSpot, house = Level2Tool.HouseSpot;
        Assert.Greater(h.x, house.x + 4f, "перед фасадом (к вокзалу)");
        Assert.Less(Vector2.Distance(new Vector2(h.x, h.z), new Vector2(house.x, house.z)), 10f, "у дома");
        Assert.Greater(Mathf.Abs(h.z - Level2Tool.PathZ), 2f, "не на тропинке к двери");
        Vector3 c = Level2Tool.HillCenter;
        Assert.AreEqual(Level2Tool.HillY(new Vector2(h.x - c.x, h.z - c.z).magnitude), h.y, 1e-4f, "стоит на склоне холма");
    }

    [Test]
    public void SkyFish_SwimAroundTheEllipse_HeadFirst_InTheSky()
    {
        var sw = new SkyFish.Swimmer { center = new Vector3(5f, 0f, -3f), radiusX = 20f, radiusZ = 10f, height = 15f, speed = 0.2f, bob = 1f };
        float loop = 2f * Mathf.PI / sw.speed;
        for (float t = 0f; t < loop; t += 0.7f)
        {
            Vector3 p = SkyFish.PathPoint(sw, t);
            Assert.That(p.y, Is.InRange(14f - 1e-3f, 16f + 1e-3f), "в небе, качается не больше bob");
            float ex = (p.x - 5f) / 20f, ez = (p.z + 3f) / 10f;
            Assert.AreEqual(1f, ex * ex + ez * ez, 1e-3f, "по эллипсу");
            Vector3 dir = SkyFish.PathPoint(sw, t + 0.05f) - p;
            Quaternion q = SkyFish.Facing(dir);
            Assert.Greater(Vector3.Dot(q * Vector3.left, dir.normalized), 0.99f, "голова (левый край картинки) -- вперёд");
            Assert.Greater((q * Vector3.up).y, 0.9f, "спиной вверх");
        }
        Vector3 a0 = SkyFish.PathPoint(sw, 0f), a1 = SkyFish.PathPoint(sw, loop);
        Assert.Less(Vector2.Distance(new Vector2(a0.x, a0.z), new Vector2(a1.x, a1.z)), 1e-2f, "круг замыкается");
    }

    [Test]
    public void CatMoon_AboveTheFireplaceWall_FollowsTheCamera_SameSize()
    {
        Vector3 dir = Level2Tool.MoonDirection;
        float half = SkyMoon.AngularSize(Level2Tool.MoonDiameter, Level2Tool.MoonDistance) * 0.5f;
        Assert.That(half * 2f, Is.InRange(6f, 16f), "крупная, но не на полнеба");
        // стена с камином: 24 м высотой на WallZ; с места появления низ луны -- над ней
        float wallTop = Mathf.Atan2(24f - 1.7f, Level2Tool.WallZ) * Mathf.Rad2Deg;
        Assert.Greater(SkyMoon.Elevation(dir) - half, wallTop, "над стеной комнаты");
        Assert.Less(SkyMoon.Elevation(dir) + half, 50f, "не над головой -- видна без задирания");
        Assert.Greater(dir.z, 0f, "впереди, куда смотришь при появлении");

        var go = new GameObject("moon");
        var camGo = new GameObject("cam");
        try
        {
            var cam = camGo.AddComponent<Camera>();
            cam.farClipPlane = 200f;
            camGo.transform.position = new Vector3(10f, 2f, -5f);
            var m = go.AddComponent<SkyMoon>();
            m.direction = dir; m.distance = 300f; m.diameter = 64f;
            m.Place(cam);
            Vector3 off = go.transform.position - camGo.transform.position;
            Assert.AreEqual(180f, off.magnitude, 1e-2f, "не дальше дальней плоскости камеры");
            Assert.Greater(Vector3.Dot(off.normalized, dir.normalized), 0.9999f);
            Assert.AreEqual(SkyMoon.AngularSize(64f, 300f), SkyMoon.AngularSize(go.transform.localScale.x, 180f), 1e-3f, "ближе -- меньше, видна той же");
            Assert.Greater(Vector3.Dot(go.transform.forward, off.normalized), 0.9999f, "лицом к камере (квад смотрит в -Z)");
            camGo.transform.position += new Vector3(-40f, 0f, 30f);
            m.Place(cam);
            off = go.transform.position - camGo.transform.position;
            Assert.Greater(Vector3.Dot(off.normalized, dir.normalized), 0.9999f, "идёшь -- луна в той же стороне");
            Assert.AreEqual(180f, off.magnitude, 1e-2f, "и не приближается");
        }
        finally { Object.DestroyImmediate(go); Object.DestroyImmediate(camGo); }
    }

    [Test]
    public void SkyFish_Schools_AboveTheLevel_AboveTheBoombox()
    {
        Assert.GreaterOrEqual(Level2Tool.Schools.Length, 3);
        foreach (Level2Tool.School sc in Level2Tool.Schools)
        {
            Assert.Greater(sc.height - 2f - 1.6f, 8f, "выше навеса и дома");
            Assert.IsTrue(Level2Tool.Area.Contains(new Vector2(sc.center.x, sc.center.z)), "над площадкой");
            Vector3 b = Level2Tool.BoomboxSpot;
            bool overBoombox = Mathf.Abs(sc.center.x - b.x) < sc.rx + 6f && Mathf.Abs(sc.center.z - b.z) < sc.rz + 22f;
            if (overBoombox)
                Assert.Greater(sc.height - 2f - 1.6f, Level2Tool.BoomboxSize.y, "над колонкой -- выше её крыши");
        }
    }
}
