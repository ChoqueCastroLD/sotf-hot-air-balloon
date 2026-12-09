using Sons.Crafting.Structures;

namespace HotAirBalloon;

// What the balloon is made of: the game's own meshes and materials (sticks, planks, rope, tarp cloth, metal), and a few
// shapes made here (the envelope, the burner's coil and can). Looked up once, when the blueprint is registered.
public static class Parts
{
    public static (Mesh Mesh, Material Mat, int Layer) Stick, Plank, Rope;
    public static Material Metal, Dark;
    public static readonly Material[] Cloth = new Material[2];
    public static Mesh Envelope, Coil, Can, Tube, Bundle;
    public static GameObject RopePrefab;
    public static bool Ready;
    public static float ClothGloss = 0.18f;

    // Natural dyes: cream and rust, gore by gore.
    public static Color Cream = new(0.80f, 0.72f, 0.56f), Rust = new(0.55f, 0.16f, 0.07f);

    static (Mesh, Material, int) Source(StructureCraftingSystem sys, int recipe, string mesh)
    {
        if (!sys._recipeDatabase.TryGetRecipeById(recipe, out var r) || !r || !r._builtPrefab) return default;
        foreach (var f in r._builtPrefab.GetComponentsInChildren<MeshFilter>(true))
            if (f.sharedMesh && f.sharedMesh.name == mesh && f.GetComponent<MeshRenderer>() is { } mr) return (f.sharedMesh, mr.sharedMaterial, f.gameObject.layer);
        return default;
    }

    public static bool Find()
    {
        if (Ready) return true;
        if (!StructureCraftingSystem.TryGetInstance(out var sys)) return false;
        Stick = Source(sys, 40, "BranchABMesh");
        Plank = Source(sys, 106, "LogPlankHalfAMesh_LOD0");
        if (!Stick.Mesh || !Plank.Mesh) return false;
        // The game's climbing rope: its mesh for every line, the prefab itself for the rope thrown to the ground.
        foreach (var g in Resources.FindObjectsOfTypeAll<RopeSetGroundHeight>())
        {
            if (!g || g.gameObject.scene.IsValid() || g.transform.root.name != "ClimbRopeElement") continue;
            RopePrefab = g.transform.root.gameObject;
            foreach (var f in RopePrefab.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh && f.sharedMesh.name == "ClimbRope" && f.GetComponent<MeshRenderer>() is { } mr) Rope = (f.sharedMesh, mr.sharedMaterial, f.gameObject.layer);
            break;
        }
        Material tarp = null, metal = null, steel = null;
        foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
        {
            if (!m || !m.shader) continue;
            switch (m.name)
            {
                case "TarpChromeDoubleSided": tarp = m; break;
                case "Metal": metal ??= m; break;
                case "Steel black": steel ??= m; break;
            }
        }
        if (!Rope.Mesh) Rope = Stick;
        var lit = Plank.Mat;
        for (var i = 0; i < 2; i++)
        {
            Cloth[i] = Keep(new Material(tarp ? tarp : lit) { name = "BalloonCloth" + i });
            Tint(Cloth[i], i == 0 ? Cream : Rust);
            Cloth[i].doubleSidedGI = true;
            // (The tarp is shiny plastic; the envelope is dull cloth.)
            if (Cloth[i].HasProperty("_Smoothness")) Cloth[i].SetFloat("_Smoothness", ClothGloss);
            if (Cloth[i].HasProperty("_Metallic")) Cloth[i].SetFloat("_Metallic", 0);
            if (Cloth[i].HasProperty("_SmoothnessRemapMax")) Cloth[i].SetFloat("_SmoothnessRemapMax", ClothGloss);
        }
        Metal = Keep(new Material(metal ? metal : lit) { name = "BalloonMetal" });
        if (!metal) Tint(Metal, new Color(0.45f, 0.45f, 0.47f));
        Dark = Keep(new Material(steel ? steel : Metal) { name = "BalloonSteel" });
        Envelope = Keep(Lathe(Shape.Gores, Shape.Rings));
        Coil = Keep(Torus(0.34f, 0.035f, 24, 8));
        Can = Keep(Cylinder(0.16f, 0.5f, 16, true));
        Tube = Keep(Cylinder(0.025f, 1, 8, false));
        Bundle = Keep(Folded());
        Ready = true;
        Core.Log($"parts: rope={(bool)RopePrefab} tarp={(bool)tarp} metal={(bool)metal} steel={(bool)steel}");
        return true;
    }

    public static void Tint(Material m, Color c)
    {
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    static T Keep<T>(T o) where T : Object
    {
        o.hideFlags = HideFlags.HideAndDontSave;
        return o;
    }

    // ---------------------------------------------------------------- the envelope

    // The classic shape: a narrow mouth over the burner widening to a round crown, as the radius at a height (0 mouth,
    // 1 crown), in metres.
    public static class Shape
    {
        public const int Gores = 16, Rings = 24;
        public const float Height = 15.5f, Radius = 7.2f, Mouth = 1.25f, Waist = 0.62f;

        public static float R(float t)
        {
            if (t <= Waist) return Mathf.Lerp(Mouth, Radius, Mathf.Pow(Mathf.Sin(t / Waist * Mathf.PI / 2), 1.25f));
            var u = (t - Waist) / (1 - Waist);
            return Radius * Mathf.Sqrt(Mathf.Max(0, 1 - u * u));
        }
    }

    // Gores in two colours (two submeshes), each one bulging a little between its load tapes like real fabric.
    static Mesh Lathe(int gores, int rings)
    {
        var per = 3;
        var cols = gores * per + 1;
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        for (var j = 0; j <= rings; j++)
        {
            var t = j / (float)rings;
            var y = t * Shape.Height;
            var r = Shape.R(t);
            // The slope of the profile, for the normal.
            var e = 0.01f;
            var dr = (Shape.R(Mathf.Min(1, t + e)) - Shape.R(Mathf.Max(0, t - e))) / (2 * e * Shape.Height);
            for (var i = 0; i < cols; i++)
            {
                var a = i / (float)(cols - 1) * Mathf.PI * 2;
                var within = i % per / (float)per;
                var bulge = 1 + 0.035f * Mathf.Sin(within * Mathf.PI) * Mathf.Clamp01(r / Shape.Radius);
                var c = Mathf.Cos(a);
                var s = Mathf.Sin(a);
                verts.Add(new Vector3(c * r * bulge, y, s * r * bulge));
                normals.Add(new Vector3(c, -dr, s).normalized);
                uvs.Add(new Vector2(i / (float)(cols - 1) * gores, t * 6));
            }
        }
        var tris = new[] { new List<int>(), new List<int>() };
        for (var j = 0; j < rings; j++)
            for (var i = 0; i < cols - 1; i++)
            {
                var a = j * cols + i;
                var b = a + cols;
                var list = tris[i / per % 2];
                list.Add(a); list.Add(b); list.Add(a + 1);
                list.Add(a + 1); list.Add(b); list.Add(b + 1);
            }
        var m = new Mesh { name = "BalloonEnvelope" };
        m.SetVertices(verts.ToArray());
        m.SetNormals(normals.ToArray());
        m.SetUVs(0, uvs.ToArray());
        m.subMeshCount = 2;
        m.SetTriangles(tris[0].ToArray(), 0);
        m.SetTriangles(tris[1].ToArray(), 1);
        m.RecalculateBounds();
        m.RecalculateTangents();
        return m;
    }

    // The envelope folded beside the basket on the blueprint: a long low heap of cloth.
    static Mesh Folded()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        const int n = 10, k = 8;
        for (var j = 0; j <= n; j++)
            for (var i = 0; i <= k; i++)
            {
                var u = j / (float)n;
                var a = i / (float)k * Mathf.PI;
                var w = 0.5f * (0.8f + 0.2f * Mathf.Sin(u * 17));
                verts.Add(new Vector3(-Mathf.Cos(a) * w, Mathf.Sin(a) * 0.5f * (0.85f + 0.15f * Mathf.Sin(u * 23 + i)), u - 0.5f));
            }
        for (var j = 0; j < n; j++)
            for (var i = 0; i < k; i++)
            {
                var a = j * (k + 1) + i;
                var b = a + k + 1;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
        var m = new Mesh { name = "BalloonFolded" };
        m.SetVertices(verts.ToArray());
        m.SetTriangles(tris.ToArray(), 0);
        m.SetUVs(0, verts.Select(v => new Vector2(v.x + 0.5f, v.z + 0.5f)).ToArray());
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Mesh Torus(float r, float tube, int seg, int sides)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (var i = 0; i <= seg; i++)
        {
            var a = i / (float)seg * Mathf.PI * 2;
            var c = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            for (var j = 0; j <= sides; j++)
            {
                var b = j / (float)sides * Mathf.PI * 2;
                var n = c.normalized * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                verts.Add(c + n * tube);
            }
        }
        for (var i = 0; i < seg; i++)
            for (var j = 0; j < sides; j++)
            {
                var a = i * (sides + 1) + j;
                var b = a + sides + 1;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
        return Make("BalloonCoil", verts, tris);
    }

    // Along y from 0 to h.
    static Mesh Cylinder(float r, float h, int seg, bool caps)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (var i = 0; i <= seg; i++)
        {
            var a = i / (float)seg * Mathf.PI * 2;
            verts.Add(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
            verts.Add(new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r));
        }
        for (var i = 0; i < seg; i++)
        {
            var a = i * 2;
            tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
            tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
        }
        if (caps)
        {
            var top = verts.Count;
            verts.Add(new Vector3(0, h, 0));
            for (var i = 0; i <= seg; i++)
            {
                var a = i / (float)seg * Mathf.PI * 2;
                verts.Add(new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r));
            }
            for (var i = 0; i < seg; i++) { tris.Add(top); tris.Add(top + i + 2); tris.Add(top + i + 1); }
        }
        return Make("BalloonCylinder", verts, tris);
    }

    static Mesh Make(string name, List<Vector3> verts, List<int> tris)
    {
        var m = new Mesh { name = name };
        m.SetVertices(verts.ToArray());
        m.SetTriangles(tris.ToArray(), 0);
        m.SetUVs(0, verts.Select(v => new Vector2(v.x + v.z, v.y)).ToArray());
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // ---------------------------------------------------------------- building

    // One mesh stretched from a to b, width × thick across (the game's mesh is scaled to fit).
    public static Transform Beam(Transform parent, (Mesh Mesh, Material Mat, int Layer) src, Vector3 a, Vector3 b, float width, float thick, Vector3 up, int item = 0)
    {
        var go = new GameObject("Part") { layer = src.Layer };
        var t = go.transform;
        t.SetParent(parent, false);
        var size = src.Mesh.bounds.size;
        var dir = b - a;
        var rot = Quaternion.LookRotation(dir, Mathf.Abs(Vector3.Dot(dir.normalized, up.normalized)) > 0.99f ? Vector3.right : up);
        var scale = new Vector3(width / Mathf.Max(0.0001f, size.x), thick / Mathf.Max(0.0001f, size.y), dir.magnitude / Mathf.Max(0.0001f, size.z));
        t.localRotation = rot;
        t.localScale = scale;
        t.localPosition = (a + b) / 2 - rot * Vector3.Scale(src.Mesh.bounds.center, scale);
        go.AddComponent<MeshFilter>().sharedMesh = src.Mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = src.Mat;
        if (item > 0) Ingredient(go, item);
        return t;
    }

    // A rope or a tube is a mesh along its y axis: turned to lie along z for Beam.
    public static Transform Line(Transform parent, (Mesh Mesh, Material Mat, int Layer) src, Vector3 a, Vector3 b, float thick, int item = 0)
    {
        var go = new GameObject("Line") { layer = src.Layer };
        var t = go.transform;
        t.SetParent(parent, false);
        var size = src.Mesh.bounds.size;
        var dir = b - a;
        t.localPosition = a;
        t.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
        t.localScale = new Vector3(thick / Mathf.Max(0.0001f, size.x), dir.magnitude / Mathf.Max(0.0001f, size.y), thick / Mathf.Max(0.0001f, size.z));
        t.localPosition = a - t.localRotation * Vector3.Scale(new Vector3(src.Mesh.bounds.center.x, src.Mesh.bounds.min.y, src.Mesh.bounds.center.z), t.localScale);
        go.AddComponent<MeshFilter>().sharedMesh = src.Mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = src.Mat;
        if (item > 0) Ingredient(go, item);
        return t;
    }

    public static Transform Piece(Transform parent, string name, Mesh mesh, Material mat, Vector3 at, Quaternion rot, Vector3 scale, int item = 0)
    {
        var go = new GameObject(name) { layer = Plank.Layer };
        var t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = at;
        t.localRotation = rot;
        t.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (item > 0) Ingredient(go, item);
        return t;
    }

    static void Ingredient(GameObject go, int item)
    {
        var ing = go.AddComponent<StructureCraftingNodeIngredient>();
        ing.OnValidate();
        ing._itemId = item;
        ing._requiresAllPreviousIngredients = true;
    }
}
