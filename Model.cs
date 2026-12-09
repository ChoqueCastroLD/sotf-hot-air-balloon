using SonsSdk;
using RedLoader;
namespace HotAirBalloon;

// The balloon's pieces, built the same way for the blueprint (each piece one ingredient) and for the real thing.
public static class Model
{
    public const int Stick = 392, LogPlank = 395, RopeItem = 403, Cloth = 415, TechMesh = 553, Wire = 418;
    const float H = Balloon.Half, W = Balloon.Wall;

    // Plank floor, four corner posts and woven stick walls, four rope lines up to the burner frame.
    public static void Basket(Transform root, bool ingredients)
    {
        var up = Vector3.up;
        int I(int item) => ingredients ? item : 0;
        for (var i = 0; i < 4; i++)
        {
            var x = -H + 0.2f + i * 0.4f;
            Parts.Beam(root, Parts.Plank, new Vector3(x, 0.05f, -H), new Vector3(x, 0.05f, H), 0.4f, 0.08f, up, I(LogPlank));
        }
        var corners = new[] { new Vector3(H, 0, H), new Vector3(-H, 0, H), new Vector3(-H, 0, -H), new Vector3(H, 0, -H) };
        foreach (var c in corners) Parts.Beam(root, Parts.Stick, c * 0.97f, c * 0.97f + up * W, 0.075f, 0.075f, Vector3.forward, I(Stick));
        // Five rows of sticks round the four sides, each row a little in and out, like weaving.
        for (var row = 0; row < 5; row++)
        {
            var y = 0.16f + row * 0.22f;
            for (var s = 0; s < 4; s++)
            {
                var a = corners[s];
                var b = corners[(s + 1) % 4];
                var outward = Vector3.Cross(b - a, up).normalized * ((row + s) % 2 == 0 ? 0.015f : -0.015f);
                Parts.Beam(root, Parts.Stick, a + up * y + outward + (a - b).normalized * 0.06f, b + up * y + outward + (b - a).normalized * 0.06f, 0.07f, 0.07f, up, I(Stick));
            }
        }
        // The flying wires from the corners to the burner frame.
        for (var i = 0; i < 4; i++)
        {
            var a = (45 + 90 * i) * Mathf.Deg2Rad;
            var top = new Vector3(Mathf.Cos(a) * 0.4f, Balloon.BurnerY, Mathf.Sin(a) * 0.4f);
            var c = new Vector3(Mathf.Sign(Mathf.Cos(a)) * H * 0.96f, W, Mathf.Sign(Mathf.Sin(a)) * H * 0.96f);
            Parts.Line(root, Parts.Rope, c, top, 0.03f, I(RopeItem));
        }
    }

    // The burner: a steel can for a body and two coils round it, on a square frame, a fuel line down to the tank.
    public static Transform Burner(Transform root, bool ingredients)
    {
        var b = new GameObject("Burner").transform;
        b.SetParent(root, false);
        b.localPosition = new Vector3(0, Balloon.BurnerY - 0.25f, 0);
        Parts.Piece(b, "Body", Parts.Can, Parts.Metal, Vector3.zero, Quaternion.identity, new Vector3(1.2f, 0.9f, 1.2f), ingredients ? TechMesh : 0);
        Parts.Piece(b, "Coil", Parts.Coil, Parts.Dark, new Vector3(0, 0.16f, 0), Quaternion.identity, Vector3.one * 0.75f, ingredients ? Wire : 0);
        Parts.Piece(b, "Coil", Parts.Coil, Parts.Dark, new Vector3(0, 0.3f, 0), Quaternion.identity, Vector3.one * 0.75f, ingredients ? Wire : 0);
        if (ingredients) return b;
        // (The frame and the fuel line come with it.)
        for (var i = 0; i < 4; i++)
        {
            var a = (45 + 90 * i) * Mathf.Deg2Rad;
            var p = new Vector3(Mathf.Cos(a) * 0.4f, 0.25f, Mathf.Sin(a) * 0.4f);
            var q = new Vector3(Mathf.Cos(a + Mathf.PI / 2) * 0.4f, 0.25f, Mathf.Sin(a + Mathf.PI / 2) * 0.4f);
            Parts.Line(b, (Parts.Tube, Parts.Dark, Parts.Plank.Layer), p, q, 0.04f);
            Parts.Line(b, (Parts.Tube, Parts.Dark, Parts.Plank.Layer), Vector3.zero + Vector3.up * 0.2f, p, 0.03f);
        }
        Parts.Line(b, (Parts.Tube, Parts.Dark, Parts.Plank.Layer), new Vector3(0.05f, 0, 0), b.InverseTransformPoint(root.TransformPoint(Balloon.CanAt + new Vector3(0, 0.5f, 0))), 0.025f);
        return b;
    }

    public static Transform FuelCan(Transform root) => Parts.Piece(root, "FuelCan", Parts.Can, Parts.Dark, Balloon.CanAt, Quaternion.identity, new Vector3(0.9f, 1, 0.9f));

    // The coiled climbing rope hanging on the rim.
    public static Transform Spool(Transform root)
    {
        var s = Parts.Piece(root, "Spool", Parts.Coil, Parts.Rope.Mat, Balloon.RopeAt + new Vector3(0, -0.2f, 0.04f), Quaternion.Euler(90, 0, 0), new Vector3(0.6f, 2.5f, 0.6f));
        return s;
    }

    public static Transform Envelope(Transform rig)
    {
        var go = new GameObject("Envelope") { layer = Parts.Plank.Layer };
        go.transform.SetParent(rig, false);
        go.AddComponent<MeshFilter>().sharedMesh = Parts.Envelope;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new[] { Parts.Cloth[0], Parts.Cloth[1] };
        return go.transform;
    }

    // The blueprint: the basket, the burner, the envelope folded in a long heap behind it with its lines laid out.
    public static GameObject Ghost(string name)
    {
        var root = new GameObject(name);
        var t = root.transform;
        Basket(t, true);
        Burner(t, true);
        for (var i = 0; i < 16; i++)
        {
            var z = -H - 0.9f - i % 8 * 0.95f;
            var layer = i / 8;
            var mat = Parts.Cloth[i % 2];
            Parts.Piece(t, "Fold", Parts.Bundle, mat, new Vector3(layer == 0 ? 0 : 0.08f, layer * 0.32f, z), Quaternion.Euler(0, layer * 4 - 2, 0), new Vector3(layer == 0 ? 1.7f : 1.25f, layer == 0 ? 0.7f : 0.6f, 1.05f), Cloth);
        }
        for (var i = 0; i < 4; i++)
        {
            var x = (i - 1.5f) * 0.3f;
            Parts.Line(t, Parts.Rope, new Vector3(x, 0.05f, -H - 0.9f), new Vector3(x * 0.5f, W * 0.6f, -H + 0.05f), 0.03f, RopeItem);
        }
        root.DontDestroyOnLoad().HideAndDontSave();
        return root;
    }
}
