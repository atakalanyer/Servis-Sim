using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Yolların üstünde dönen altın paralar. Serbest modda keşfetmeyi ödüllendirir, diğer modlarda bonus puandır.
/// Toplanan her para puan verir ve ekrandaki altın sayacını artırır.
/// </summary>
public class Collectibles : MonoBehaviour
{
    class Coin
    {
        public Transform root;
        public Vector3 pos;
        public float phase;
        public bool taken;
        public float respawnAt;
    }

    readonly List<Coin> coins = new List<Coin>();
    GameManager gm;
    int target;
    int points;
    bool respawn;
    System.Random rng;
    float scanT;

    public void Init(GameManager manager, int count, int pointsEach, bool respawnEnabled)
    {
        gm = manager;
        target = count;
        points = pointsEach;
        respawn = respawnEnabled;
        rng = new System.Random(System.Environment.TickCount);
        var map = MapRuntime.I;
        if (map == null || map.Graph == null || !map.Graph.Valid) return;
        for (int i = 0; i < target; i++)
        {
            Vector3 p;
            if (!PickSpot(out p)) break;
            coins.Add(MakeCoin(p, i));
        }
    }

    bool PickSpot(out Vector3 pos)
    {
        pos = Vector3.zero;
        var map = MapRuntime.I;
        var g = map.Graph;
        for (int t = 0; t < 120; t++)
        {
            int i = rng.Next(g.Count);
            if (g.Comp[i] != g.MainComp || g.Margin[i] < 0.3f) continue;
            Vector3 p = g.P[i] + Vector3.up * 1.6f;
            Vector3 d = p - map.SpawnPos; d.y = 0f;
            if (d.magnitude < 25f) continue;
            bool near = false;
            for (int k = 0; k < coins.Count; k++)
            {
                Vector3 q = coins[k].pos - p; q.y = 0f;
                if (q.magnitude < 35f) { near = true; break; }
            }
            if (near) continue;
            pos = p;
            return true;
        }
        return false;
    }

    Coin MakeCoin(Vector3 p, int seed)
    {
        var root = new GameObject("Coin").transform;
        root.SetParent(transform, false);
        root.position = p;
        var disc = Prim.MakeGlow(PrimitiveType.Cylinder, "Disc", root, Vector3.zero, new Vector3(1.5f, 0.09f, 1.5f), new Color(1f, 0.78f, 0.1f, 0.95f));
        disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var ring = Prim.MakeGlow(PrimitiveType.Cylinder, "Rim", root, Vector3.zero, new Vector3(1.8f, 0.05f, 1.8f), new Color(1f, 0.95f, 0.5f, 0.35f));
        ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        return new Coin { root = root, pos = p, phase = seed * 0.9f };
    }

    void Update()
    {
        if (gm == null || gm.player == null) return;
        float t = Time.time;
        Vector3 pp = gm.player.position;
        for (int i = 0; i < coins.Count; i++)
        {
            var c = coins[i];
            if (c.taken)
            {
                if (respawn && Time.time >= c.respawnAt)
                {
                    Vector3 np;
                    if (PickSpot(out np))
                    {
                        c.pos = np;
                        c.root.position = np;
                        c.root.gameObject.SetActive(true);
                        c.taken = false;
                    }
                    else c.respawnAt = Time.time + 5f;
                }
                continue;
            }
            float bob = Mathf.Sin(t * 2.2f + c.phase) * 0.18f;
            c.root.position = c.pos + Vector3.up * bob;
            c.root.rotation = Quaternion.Euler(0f, t * 140f + c.phase * 40f, 0f);
            if (!gm.IsPlaying) continue;
            Vector3 d = c.pos - pp;
            if (Mathf.Abs(d.y) < 4f)
            {
                d.y = 0f;
                if (d.sqrMagnitude < 4.2f * 4.2f) Collect(c);
            }
        }
    }

    void Collect(Coin c)
    {
        c.taken = true;
        c.respawnAt = Time.time + 25f;
        c.root.gameObject.SetActive(false);
        UIAudio.Coin();
        gm.CoinTaken(points);
    }
}
