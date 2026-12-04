using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Ayarlar, nasıl oynanır, hakkında.</summary>
public partial class MenuUI
{
    /// <summary>Hakkında ekranındaki ekip listesi. İsimleri kendi ekibine göre değiştir.</summary>
    public static readonly string[][] Team =
    {
        new[] { "Harita ve Sahne", "Salih DİNÇ" },
        new[] { "Araç Modeli ve Sürüş", "Ata KALANYER" },
        new[] { "Ses ve Müzik", "Enes BACAĞIKIRIK" },
        new[] { "Arayüz (UI / UX)", "Ömer Faruk GURUR" }
    };

    bool settingsDirty;
    float settingsLast;

    void OnDestroy()
    {
        GameData.Save();
    }

    void MarkDirty() { settingsDirty = true; }

    // ================================================================== AYARLAR
    void BuildSettings(RectTransform p)
    {
        Header(p, "AYARLAR", false);
        var d = GameData.D;

        // ---------------- ses
        var a = Ui.Card(p, "Audio", Theme.Card, 36);
        a.At(0.5f, 0.5f, -450f, -40f, 860f, 800f);
        var at = Ui.Txt(a, "SES", 44, Theme.Yellow, TextAlignmentOptions.MidlineLeft, true);
        at.rectTransform.At(0f, 1f, 40f, -26f, 400f, 60f);

        SliderRow(a, -120f, "sound", "Genel ses", d.master, v => { d.master = v; GameData.ApplySettings(); MarkDirty(); });
        SliderRow(a, -270f, "music", "Müzik", d.music, v => { d.music = v; UIAudio.Refresh(); MarkDirty(); });
        SliderRow(a, -420f, "bolt", "Efektler", d.sfx, v => { d.sfx = v; UIAudio.Refresh(); MarkDirty(); });

        var ctl = Ui.Button(a, "KONTROLLER", BtnStyle.Blue, 780f, 90f, () => Go(MenuScreen.Controls), "wheel", 36);
        ctl.GetComponent<RectTransform>().At(0.5f, 1f, 0f, -548f, 780f, 90f);

        var test = Ui.Button(a, "KORNA TESTİ", BtnStyle.Orange, 360f, 90f, () => UIAudio.CarHorn(), "sound", 32);
        test.GetComponent<RectTransform>().At(0f, 0f, 40f, 50f, 360f, 90f);
        var test2 = Ui.Button(a, "ÖDÜL SESİ", BtnStyle.Teal, 360f, 90f, () => UIAudio.Coin(), null, 32);
        test2.GetComponent<RectTransform>().At(1f, 0f, -40f, 50f, 360f, 90f);

        // ---------------- grafik ve oyun
        var g = Ui.Card(p, "Gfx", Theme.Card, 36);
        g.At(0.5f, 0.5f, 450f, -40f, 860f, 800f);
        var gt = Ui.Txt(g, "GRAFİK VE OYUN", 44, Theme.Yellow, TextAlignmentOptions.MidlineLeft, true);
        gt.rectTransform.At(0f, 1f, 40f, -26f, 600f, 60f);

        // kalite seçici
        var ql = Ui.Txt(g, "Grafik kalitesi", 34, Color.white, TextAlignmentOptions.MidlineLeft, true);
        ql.rectTransform.At(0f, 1f, 40f, -120f, 300f, 50f);
        string[] qnames = { "DÜŞÜK", "ORTA", "YÜKSEK" };
        var qb = new UIButton[3];
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            qb[i] = Ui.Button(g, qnames[i], GameData.GfxLevel == i ? BtnStyle.Yellow : BtnStyle.Dark, 150f, 70f, () =>
            {
                d.quality = idx;
                GameData.ApplySettings();
                MarkDirty();
                for (int k = 0; k < 3; k++) qb[k].SetStyle(k == idx ? BtnStyle.Yellow : BtnStyle.Dark);
                Toast("Grafik kalitesi: " + qnames[idx], "info");
            }, null, 26);
            qb[i].GetComponent<RectTransform>().At(1f, 1f, -40f - (2 - i) * 160f, -110f, 150f, 70f);
        }

        int row = 0;
        if (!Application.isMobilePlatform) SwitchRow(g, -210f - 90f * row++, "Dikey senkron (VSync)", d.vsync, v => { d.vsync = v; GameData.ApplySettings(); MarkDirty(); });
        SwitchRow(g, -210f - 90f * row++, "FPS sayacını göster", d.showFps, v => { d.showFps = v; MarkDirty(); });
        SwitchRow(g, -210f - 90f * row++, "Titreşim", d.haptics, v => { d.haptics = v; MarkDirty(); });

        var nl = Ui.Txt(g, "Şoför adı", 34, Color.white, TextAlignmentOptions.MidlineLeft, true);
        nl.rectTransform.At(0f, 1f, 40f, -210f - 90f * row - 10f, 300f, 50f);
        var ni = Ui.Input(g, 520f, 80f, "Adın", d.name, 14);
        ni.GetComponent<RectTransform>().At(1f, 1f, -40f, -210f - 90f * row - 0f, 520f, 80f);
        ni.onEndEdit.AddListener(v =>
        {
            string n = v.Trim();
            if (n.Length >= 2) { d.name = n; GameData.Save(); Toast("Ad güncellendi", "user"); }
            else ni.text = d.name;
        });

        var reset = Ui.Button(g, "İLERLEMEYİ SIFIRLA", BtnStyle.Red, 560f, 96f, ConfirmReset, "warning", 34);
        reset.GetComponent<RectTransform>().At(0.5f, 0f, 0f, 40f, 560f, 96f);
        var rn = Ui.Txt(g, "Altın, bölümler, garaj ve başarımlar silinir.", 24, Theme.Dim, TextAlignmentOptions.Center, true);
        rn.rectTransform.At(0.5f, 0f, 0f, 146f, 780f, 34f);

        tickers.Add(() =>
        {
            if (settingsDirty && Time.unscaledTime - settingsLast > 0.5f)
            {
                settingsLast = Time.unscaledTime;
                settingsDirty = false;
                GameData.Save();
            }
        });
    }

    void SliderRow(RectTransform card, float y, string icon, string label, float value, Action<float> changed)
    {
        var ic = Ui.Icon(card, icon, 52f, Theme.Teal);
        ic.rectTransform.At(0f, 1f, 40f, y, 52f, 52f);
        var l = Ui.Txt(card, label, 34, Color.white, TextAlignmentOptions.MidlineLeft, true);
        l.rectTransform.At(0f, 1f, 110f, y + 2f, 300f, 50f);
        var pct = Ui.Txt(card, Mathf.RoundToInt(value * 100f) + "%", 32, Theme.Yellow, TextAlignmentOptions.MidlineRight, true);
        pct.rectTransform.At(1f, 1f, -40f, y + 2f, 120f, 50f);
        var s = Ui.SliderBar(card, 560f, value, v => { pct.text = Mathf.RoundToInt(v * 100f) + "%"; changed(v); });
        s.GetComponent<RectTransform>().At(0f, 1f, 110f, y - 62f, 560f, 48f);
    }

    void SwitchRow(RectTransform card, float y, string label, bool value, Action<bool> changed)
    {
        var l = Ui.Txt(card, label, 34, Color.white, TextAlignmentOptions.MidlineLeft, true);
        l.rectTransform.At(0f, 1f, 40f, y, 520f, 50f);
        var sw = Ui.Switch(card, value, changed);
        sw.GetComponent<RectTransform>().At(1f, 1f, -40f, y - 1f, 100f, 52f);
    }

    void ConfirmReset()
    {
        if (modal != null && modal.IsOpen) return;
        modal = UIModal.Open(root, "EMİN MİSİN?", 860f, 460f);
        var m = modal;
        var t = Ui.Txt(m.content, "Tüm ilerlemen silinecek. Bu işlem geri alınamaz!", 36, Color.white, TextAlignmentOptions.Center, true, true);
        t.rectTransform.At(0.5f, 1f, 0f, 0f, 740f, 120f);
        var row = Ui.HBox(m.content, "Row", 24f);
        row.At(0.5f, 0f, 0f, 20f, 760f, 100f);
        Ui.Button(row, "VAZGEÇ", BtnStyle.Green, 360f, 96f, () => m.Close(), null, 36);
        Ui.Button(row, "SIFIRLA", BtnStyle.Red, 360f, 96f, () =>
        {
            GameData.ResetAll();
            dailyPrompted = false;
            m.Close();
            Toast("İlerleme sıfırlandı", "warning", true);
            Go(MenuScreen.Home, false);
        }, "warning", 36);
    }

    // ================================================================== NASIL OYNANIR
    void KeyCap(Transform parent, string key, float w = 84f)
    {
        var rt = Ui.NewRt("Key", parent);
        rt.sizeDelta = new Vector2(w, 64f);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = 64f;
        var lip = Ui.Panel(rt, "Lip", 16, new Color(0.08f, 0.1f, 0.25f));
        lip.rectTransform.Fill();
        var face = Ui.Panel(rt, "Face", 16, Color.white);
        face.rectTransform.Fill();
        face.rectTransform.offsetMin = new Vector2(0f, 7f);
        face.gameObject.AddComponent<UIGradient>().Set(Color.white, new Color(0.78f, 0.82f, 0.94f));
        var t = Ui.Txt(face.rectTransform, key, key.Length > 3 ? 24 : 32, Theme.Ink, TextAlignmentOptions.Center, true);
        t.rectTransform.Fill();
    }

    void ControlRow(RectTransform card, float y, string[] keys, string text)
    {
        var row = Ui.HBox(card, "Keys", 10f, TextAnchor.MiddleLeft);
        row.At(0f, 1f, 36f, y, 300f, 64f);
        for (int i = 0; i < keys.Length; i++) KeyCap(row, keys[i], keys[i].Length > 3 ? 190f : 84f);
        var t = Ui.Txt(card, text, 30, Color.white, TextAlignmentOptions.MidlineLeft, true);
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.rectTransform.At(0f, 1f, 340f, y - 4f, 490f, 56f);
    }

    void BuildHowTo(RectTransform p)
    {
        Header(p, "NASIL OYNANIR", false);

        var c = Ui.Card(p, "Controls", Theme.Card, 36);
        c.At(0.5f, 0.5f, -450f, -40f, 860f, 800f);
        var ct = Ui.Txt(c, "KONTROLLER", 44, Theme.Yellow, TextAlignmentOptions.MidlineLeft, true);
        ct.rectTransform.At(0f, 1f, 40f, -24f, 500f, 60f);
        ControlRow(c, -96f, new[] { "W", "S" }, "Gaz / Fren - Geri");
        ControlRow(c, -164f, new[] { "A", "D" }, "Direksiyon");
        ControlRow(c, -232f, new[] { "BOŞLUK" }, "El freni");
        ControlRow(c, -300f, new[] { "H" }, "Korna");
        ControlRow(c, -368f, new[] { "Q", "E" }, "Sol / Sağ sinyal");
        ControlRow(c, -436f, new[] { "L", "X" }, "Far / Dörtlü flaşör");
        ControlRow(c, -504f, new[] { "1", "6" }, "Kamera (C: sıradaki)");
        ControlRow(c, -572f, new[] { "R", "M" }, "Yola koy / Harita");
        ControlRow(c, -640f, new[] { "T", "Y" }, "Radyo ekranı / sonraki");
        ControlRow(c, -708f, new[] { "ESC" }, "Duraklat");

        var r = Ui.Card(p, "Rules", Theme.Card, 36);
        r.At(0.5f, 0.5f, 450f, -40f, 860f, 800f);
        var rt = Ui.Txt(r, "OYUN KURALLARI", 44, Theme.Yellow, TextAlignmentOptions.MidlineLeft, true);
        rt.rectTransform.At(0f, 1f, 40f, -24f, 600f, 60f);
        string[] rules =
        {
            "Sarı duraklara yavaşça gir ve bekle: yolcular biner. Ok ve harita seni yönlendirir.",
            "Görev Modu: duraklar sırayla açılır. Gidişte yolcuları al, varışta bırak; dönüşte yolcular araçta başlar.",
            "Peş peşe teslimler kombo çarpanını artırır.",
            "Yakıt bitmeden istasyona uğra, depo dolsun. Çarpışma canı azaltır.",
            "Süre bitmeden varış noktasına ulaş; kalan süre ve sağlam servis yıldız getirir. Çukur, tümsek, kaygan zemin ve barikata dikkat!",
            "Serbest Mod: süre ve yakıt yok, şehri keşfet. Görevleri bitirdikçe garajda yeni araçlar açılır (iç kamerası olanlar da var).",
            "Telefonda: Ayarlar > Kontroller'den direksiyon, ok veya eğim seç."
        };
        var sr = Ui.Scroll(r, "RulesScroll", true, 14f, 0);
        sr.GetComponent<RectTransform>().Fill(30f, 30f, 100f, 24f);
        for (int i = 0; i < rules.Length; i++)
        {
            var rowRt = Ui.NewRt("Rule" + i, sr.content);
            var txm = Ui.Txt(rowRt, rules[i], 28, Color.white, TextAlignmentOptions.TopLeft, false, true);
            float th = Mathf.Max(44f, txm.GetPreferredValues(rules[i], 700f, 0f).y + 6f);
            rowRt.sizeDelta = new Vector2(780f, th);
            var dot = Ui.Img(rowRt, "Dot", Sprites.Circle(), i % 2 == 0 ? Theme.Yellow : Theme.Teal);
            dot.rectTransform.At(0f, 1f, 22f, -2f, 40f, 40f);
            var n = Ui.Txt(dot.rectTransform, (i + 1).ToString(), 24, Theme.Ink, TextAlignmentOptions.Center, true);
            n.rectTransform.Fill();
            txm.rectTransform.At(0f, 1f, 80f, -2f, 690f, th);
        }
        Ui.Spacer(sr.content, 10f, 10f);
        Ui.Rebuild(sr.content);
    }

    // ================================================================== HAKKINDA
    void BuildCredits(RectTransform p)
    {
        Header(p, "HAKKINDA", false);

        var c = Ui.Card(p, "Card", Theme.Card, 40);
        c.At(0.5f, 0.5f, 0f, -50f, 1300f, 800f);
        UITween.Pop(c, 0.4f, 0.92f);

        var bus = BusView.Create(c, 420f, GameData.SelectedColor, GameData.D.finish);
        bus.spin = 200f;
        bus.GetComponent<RectTransform>().At(0.5f, 1f, 0f, -20f, 420f, 210f);
        var t1 = Ui.Txt(c, "SERVİS SİMÜLATÖR", 72, Theme.Yellow, TextAlignmentOptions.Center, true);
        t1.rectTransform.At(0.5f, 1f, 0f, -240f, 1200f, 96f);
        var sep = Ui.Divider(c, 1100f);
        sep.rectTransform.At(0.5f, 1f, 0f, -370f, 1100f, 2f);

        for (int i = 0; i < Team.Length; i++)
        {
            float y = -410f - i * 84f;
            // unvan solda, isim aynı satırda sağda (ortak font/boyut); uzun metin otomatik küçülür, taşmaz
            var role = Ui.Txt(c, Team[i][0], 36, Theme.Teal, TextAlignmentOptions.MidlineLeft, true);
            role.rectTransform.At(0f, 1f, 130f, y, 540f, 56f);
            role.enableAutoSizing = true; role.fontSizeMin = 24f; role.fontSizeMax = 36f;
            var who = Ui.Txt(c, Team[i][1], 36, Color.white, TextAlignmentOptions.MidlineRight, true);
            who.rectTransform.At(1f, 1f, -130f, y, 580f, 56f);
            who.enableAutoSizing = true; who.fontSizeMin = 24f; who.fontSizeMax = 36f;
        }

        var tech = Ui.Txt(c, "Unity 6 • C# • URP     " + GameConfig.Version, 28, Theme.Dim, TextAlignmentOptions.Center, true);
        tech.rectTransform.At(0.5f, 0f, 0f, 30f, 1200f, 40f);
    }
}
