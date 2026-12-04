using System.Collections.Generic;
using UnityEngine;

/// <summary>Approach = yaklaşma/bekleme bölgesi (yalnızca TALEP bilgisi, doluluk KAYDETMEZ); Entry = kavşağa fiilen giriş bölgesi (doluluk kaydı);
/// Exit = kavşaktan çıkış bölgesi (kayıt silme doğrulaması).</summary>
public enum SensorKind { Approach = 0, Entry = 1, Exit = 2 }

/// <summary>Sensörün tanıdığı cisimler: NPC trafik araçları ve oyuncu minibüsü (MapRuntime.Rb). Collider'ların bağlı olduğu Rigidbody ile eşlenir.</summary>
public static class SensorActors
{
    static Rigidbody cachedRb;
    static Collider[] cachedCols;

    public static bool IsPlayer(Rigidbody rb)
    {
        var m = MapRuntime.I;
        return rb != null && m != null && m.Rb != null && rb == m.Rb;
    }

    /// <summary>Oyuncunun gövdesinin (WheelCollider ve trigger hariç) birleşik dünya sınırları; bulunamazsa Rigidbody konumu etrafında makul bir kutu.</summary>
    public static Bounds PlayerBounds(Rigidbody rb)
    {
        if (rb != cachedRb || cachedCols == null)
        {
            cachedRb = rb;
            cachedCols = rb != null ? rb.GetComponentsInChildren<Collider>(true) : new Collider[0];
        }
        bool any = false; Bounds b = new Bounds(rb != null ? rb.position : Vector3.zero, new Vector3(2.5f, 2f, 6f));
        for (int i = 0; i < cachedCols.Length; i++)
        {
            var c = cachedCols[i];
            if (c == null || c.isTrigger || c is WheelCollider || !c.enabled || !c.gameObject.activeInHierarchy) continue;
            if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
        }
        return b;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cachedRb = null; cachedCols = null; }
}

/// <summary>
/// Kavşak sensörü: yolun geometrisine göre yerleştirilen tetik (trigger) kutusu. NPC araçları ve oyuncu minibüsünü sayar; diğer cisimler yok sayılır.
/// Olay mantığı <see cref="IntersectionController"/> içindedir; bu sınıf yalnızca güvenilir temas listesi tutar:
///  * Cisim başına temas eden collider sayısı tutulur (birden çok collider / tekrarlı OnTriggerEnter cismi bir kez sayar).
///  * Yok edilen ya da yeniden doğurulup ışınlanan araç için OnTriggerExit gelmeyebilir: <see cref="Prune"/> yalnızca TEMAS listesini (doluluk kaydını DEĞİL) temizler.
///  * Fiziksel çarpışma yaratmaz (isTrigger); NPC katmanı (31) ile Default (0) çarpışma matrisinde açıktır.
/// </summary>
public class IntersectionSensor : MonoBehaviour
{
    [System.NonSerialized] public IntersectionController owner;
    [System.NonSerialized] public Vector3 travel;      // bu sensörün beklediği seyir yönü (düz, normalize)
    public SensorKind kind;
    public int arm, lane;
    public string label;

    BoxCollider col;
    readonly Dictionary<Rigidbody, int> contacts = new Dictionary<Rigidbody, int>();
    readonly Dictionary<Rigidbody, TrafficVehicle> npcOf = new Dictionary<Rigidbody, TrafficVehicle>();
    readonly List<Rigidbody> tmp = new List<Rigidbody>();

    /// <summary>Şu an sensörle temas eden cisimler (Rigidbody → temas eden collider sayısı).</summary>
    public Dictionary<Rigidbody, int> Contacts { get { return contacts; } }

    /// <summary>Rigidbody bir NPC'ye aitse onu döndürür (oyuncu / bilinmeyen için null).</summary>
    public TrafficVehicle NpcOf(Rigidbody rb)
    {
        TrafficVehicle v;
        return npcOf.TryGetValue(rb, out v) ? v : null;
    }

    public void Setup(BoxCollider c) { col = c; }

    /// <summary>Collider bir NPC ya da oyuncuya aitse true; rb ve (NPC ise) araç çıkarılır.</summary>
    static bool Resolve(Collider other, out Rigidbody rb, out TrafficVehicle npc)
    {
        npc = null; rb = other.attachedRigidbody;
        if (rb == null) return false;
        npc = rb.GetComponent<TrafficVehicle>();
        return npc != null || SensorActors.IsPlayer(rb);
    }

    void OnTriggerEnter(Collider other)
    {
        Rigidbody rb; TrafficVehicle v;
        if (owner == null || !Resolve(other, out rb, out v)) return;
        int n;
        contacts.TryGetValue(rb, out n);
        contacts[rb] = n + 1;
        if (n == 0) { npcOf[rb] = v; owner.SensorEntered(this, rb, v); }
    }

    void OnTriggerExit(Collider other)
    {
        Rigidbody rb; TrafficVehicle v;
        if (owner == null || !Resolve(other, out rb, out v)) return;
        int n;
        if (!contacts.TryGetValue(rb, out n)) return;
        if (n <= 1) { contacts.Remove(rb); npcOf.Remove(rb); owner.SensorLeft(this, rb, v); }
        else contacts[rb] = n - 1;
    }

    /// <summary>Bayat TEMASLARI siler: cisim yok edilmiş ya da sınırları artık sensörle kesişmiyorsa (ışınlanma / yeniden doğma, Exit olayı gelmemiş).
    /// Doluluk kaydı buradan etkilenmez: kayıt yalnızca denetleyicinin doğrulanmış koşullarıyla silinir.</summary>
    public void Prune()
    {
        if (contacts.Count == 0) return;
        tmp.Clear();
        foreach (var kv in contacts)
        {
            var rb = kv.Key;
            if (rb == null || col == null) { tmp.Add(rb); continue; }
            TrafficVehicle v;
            npcOf.TryGetValue(rb, out v);
            Bounds b = v != null ? v.WorldBounds : SensorActors.PlayerBounds(rb);
            if (!col.bounds.Intersects(b)) tmp.Add(rb);
        }
        // Unity nesneleri yok edilse de örnek kimliği ile karma korunur: Remove güvenle çalışır
        for (int i = 0; i < tmp.Count; i++) { contacts.Remove(tmp[i]); npcOf.Remove(tmp[i]); }
    }
}
