using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Garaj arka planında sürüklemeyi (araç döndürme / stiker taşıma) ve fare tekerleğini (yakınlaştırma) yakalar.</summary>
public class GarageDragSurface : MonoBehaviour, IDragHandler, IScrollHandler
{
    public Action<Vector2> onDrag;
    public Action<float> onScroll;
    public void OnDrag(PointerEventData e) { if (onDrag != null) onDrag(e.delta); }
    public void OnScroll(PointerEventData e) { if (onScroll != null) onScroll(e.scrollDelta.y * 0.06f); }
}

/// <summary>Garaj ekranı yok edilirken (ekran değişimi, sahne geçişi) yarım kalmış önizlemeyi geri alır.</summary>
public class GaragePreviewGuard : MonoBehaviour
{
    void OnDestroy() { MenuUI.AbortPreview(); }
}

/// <summary>Garaj: boya, jant, cam filmi, far + neon, stiker, performans ve plaka sekmeleri.</summary>
public partial class MenuUI
{
    BusView garageBus;
    TMP_Text garageName, plateTxt;
    RectTransform garageVeh, garageContent, garageTabs;
    int garageTab;
    int decalSel = -1;
    bool garageMove;
    GItem pending;
    static string previewSnap;
    static bool previewing;

    static readonly string[] TabNames = { "BOYA", "JANT", "CAM", "IŞIK", "KAPORTA", "STİKER", "KORNA", "TUNİNG", "PLAKA" };

    class GItem
    {
        public string name;
        public Color col = Color.white;
        public Sprite spr;
        public int price;
        public bool owned, selected;
        public Func<bool> buy;
        public Action select;
        public Action tap;   // tıklanınca (satın alma olmadan) çalışır: ses önizlemesi
    }

    void BuildGarage(RectTransform p)
    {
        pending = null; previewing = false; GameData.Preview = false;
        garageMove = false;
        decalSel = -1;
        var dragGo = Ui.NewRt("DragSurface", p);
        dragGo.Fill();
        var dragImg = dragGo.gameObject.AddComponent<Image>();
        dragImg.color = new Color(0f, 0f, 0f, 0f);
        dragImg.raycastTarget = true;
        var ds = dragGo.gameObject.AddComponent<GarageDragSurface>();
        ds.onDrag = GarageDrag;
        ds.onScroll = v => { if (MapRuntime.I != null) MapRuntime.I.GarageZoom(v); };
        dragGo.SetAsFirstSibling();
        p.gameObject.AddComponent<GaragePreviewGuard>();

        Header(p, "GARAJ", false);

        // sahne (haritada gerçek araç varsa arkada o görünür, renk anında değişir)
        garageBus = null;
        if (!use3D)
        {
            var spot = Ui.Glow(p, new Color(0.5f, 0.7f, 1f, 0.35f), 1100f);
            spot.rectTransform.At(0f, 0.5f, 470f, 20f, 1100f, 1100f);
            var floor = Ui.Img(p, "Floor", Sprites.Soft(120, 50), new Color(1f, 1f, 1f, 0.12f), true);
            floor.rectTransform.At(0f, 0.5f, 470f, -250f, 920f, 150f);

            garageBus = BusView.Create(p, 980f, GameData.SelectedColor, GameData.D.finish);
            garageBus.spin = 0f;
            var brt = garageBus.GetComponent<RectTransform>();
            brt.At(0f, 0.5f, 470f, -30f, 980f, 490f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            UITween.Pop(brt, 0.5f, 0.85f);
        }

        garageName = Ui.Txt(p, "", 38, Color.white, TextAlignmentOptions.Center, true);
        garageName.rectTransform.At(0f, 1f, 330f, -236f, 600f, 56f);
        garageName.rectTransform.pivot = new Vector2(0.5f, 1f);

        // araç seçimi (görev tamamladıkça yeni araçlar açılır)
        garageVeh = Ui.NewRt("Vehicles", p);
        garageVeh.At(0f, 1f, 40f, -134f, 600f, 84f);

        // plaka artık araca gerçek 3B olarak takılı (VehicleColorApplier.ApplyPlate); ekranda ayrı kutu yok

        // sağ panel: sekmeler + içerik
        var panel = Ui.Card(p, "Panel", Theme.Bg1, 38);
        panel.At(1f, 0.5f, -40f, -50f, 820f, 860f);
        garageTabs = Ui.NewRt("Tabs", panel);
        garageTabs.At(0f, 1f, 28f, -20f, 764f, 72f);
        garageContent = Ui.NewRt("Content", panel);
        garageContent.At(0f, 1f, 0f, -108f, 820f, 740f);

        RefreshGarage();
    }

    void RefreshGarage()
    {
        if (garageContent == null) return;
        var d = GameData.D;
        if (garageBus != null) garageBus.SetColor(GameData.SelectedColor, d.finish);
        if (use3D && MapRuntime.I != null) MapRuntime.I.RefreshCarLook();
        FillVehicleCards();
        garageName.text = GameData.ColorNames[d.color] + "  •  " + GameData.FinishNames[d.finish];

        for (int i = garageTabs.childCount - 1; i >= 0; i--) Destroy(garageTabs.GetChild(i).gameObject);
        for (int i = 0; i < TabNames.Length; i++)
        {
            int idx = i;
            var b = Ui.Button(garageTabs, TabNames[i], i == garageTab ? BtnStyle.Yellow : BtnStyle.Dark, 82f, 72f, () =>
            {
                if (garageTab == idx) return;
                CancelPreview();
                UIAudio.StopHorn();   // uzun melodili korna önizlemesi sekme değişince susar
                garageTab = idx;
                garageMove = false;
                RefreshGarage();
            }, null, 16);
            b.GetComponent<RectTransform>().At(0f, 1f, i * 85.2f, 0f, 82f, 72f);
        }

        for (int i = garageContent.childCount - 1; i >= 0; i--) Destroy(garageContent.GetChild(i).gameObject);
        switch (garageTab)
        {
            case 0: TabPaint(); break;
            case 1: TabRims(); break;
            case 2: TabGlass(); break;
            case 3: TabLights(); break;
            case 4: TabKit(); break;
            case 5: TabDecals(); break;
            case 6: TabHorns(); break;
            case 7: TabTune(); break;
            default: TabPlate(); break;
        }
        PreviewBar();
    }

    // ------------------------------------------------------------------ önizleme (satın almadan dene)
    public static void AbortPreview()
    {
        if (!previewing) return;
        previewing = false;
        GameData.Preview = false;
        GameData.Restore(previewSnap);
        try { if (MapRuntime.I != null) MapRuntime.I.RefreshCarLook(); } catch (Exception) { }
    }

    void CancelPreview()
    {
        if (!previewing) { pending = null; return; }
        AbortPreview();
        pending = null;
    }

    void StartPreview(GItem it)
    {
        if (!previewing) { previewSnap = GameData.Snapshot(); previewing = true; }
        else GameData.Restore(previewSnap);
        GameData.Preview = true;
        pending = it;
        it.select();
    }

    void ConfirmPreview()
    {
        var it = pending;
        if (it == null) return;
        string snap = previewSnap;
        GameData.Restore(snap);        // önizlemeyi geri al, sonra gerçekten satın al
        GameData.Preview = false;
        previewing = false;
        if (it.buy != null && it.buy()) { pending = null; it.select(); Bought(it.name); }
        else
        {
            // yetmedi: önizlemeyi sürdür
            UIAudio.Error(); Toast("Yetersiz altın!", "coin", true);
            StartPreview(it);
        }
        RefreshGarage();
    }

    void PreviewBar()
    {
        if (pending == null) return;
        var it = pending;
        var bar = Ui.Card(garageContent, "PreviewBar", Theme.Card2, 24, false, true);
        bar.At(0f, 1f, 26f, -664f, 768f, 70f);
        var t = Ui.Txt(bar, "ÖNİZLEME: " + it.name, 24, Theme.Yellow, TextAlignmentOptions.MidlineLeft, true);
        t.rectTransform.At(0f, 0.5f, 20f, 0f, 330f, 40f);
        t.enableAutoSizing = true; t.fontSizeMin = 14; t.fontSizeMax = 24;
        bool can = GameData.D.coins >= it.price;
        var buy = Ui.Button(bar, "SATIN AL  " + it.price, can ? BtnStyle.Green : BtnStyle.Blue, 230f, 56f, ConfirmPreview, "coin", 22);
        buy.GetComponent<RectTransform>().At(1f, 0.5f, -168f, 0f, 230f, 56f);
        var no = Ui.Button(bar, "VAZGEÇ", BtnStyle.Dark, 140f, 56f, () => { CancelPreview(); RefreshGarage(); }, null, 22);
        no.GetComponent<RectTransform>().At(1f, 0.5f, -14f, 0f, 140f, 56f);
    }

    // ------------------------------------------------------------------ sürükleme: araç döndür / stiker taşı
    void GarageDrag(Vector2 d)
    {
        var m = MapRuntime.I;
        if (m == null) return;
        var list = GameData.D.decals;
        if (garageMove && garageTab == 5 && decalSel >= 0 && decalSel < list.Count) { m.MoveDecal(decalSel, d); return; }
        m.GarageRotate(-d.x * 0.35f, -d.y * 0.012f);
    }

    // ------------------------------------------------------------------ ortak parçalar
    TMP_Text SectionLabel(string text, float y)
    {
        var l = Ui.Txt(garageContent, text, 32, Theme.Yellow, TextAlignmentOptions.MidlineLeft, true);
        l.rectTransform.At(0f, 1f, 32f, -y, 600f, 44f);
        return l;
    }

    TMP_Text HintText(string text, float y)
    {
        if (pending != null) return null;
        var h = Ui.Txt(garageContent, text, 24, Theme.Dim, TextAlignmentOptions.Center, false);
        h.rectTransform.At(0.5f, 1f, 0f, -y, 760f, 34f);
        return h;
    }

    void Bought(string name)
    {
        UIAudio.Unlock();
        Toast(name + " satın alındı!", "check");
    }

    /// <summary>Kart ızgarası: seçili / sahip / fiyat durumunu gösterir; tıklayınca seç ya da satın al.</summary>
    void GridItems(float x, float y, int cols, float cw, float ch, float gap, List<GItem> items)
    {
        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            int col = i % cols, row = i / cols;
            var cell = Ui.Card(garageContent, "Item" + i, it.selected ? Theme.Card2 : Theme.Card, 22, false, true);
            cell.At(0f, 1f, x + col * (cw + gap), -(y + row * (ch + gap)), cw, ch);

            float pv = Mathf.Min(cw - 28f, ch - 66f);
            if (it.spr != null)
            {
                var im = Ui.Img(cell, "Pv", it.spr, it.col);
                im.preserveAspect = true;
                im.rectTransform.At(0.5f, 1f, 0f, -10f, pv, pv);
            }
            else
            {
                var sw = Ui.Img(cell, "Sw", Sprites.Circle(), it.col);
                sw.rectTransform.At(0.5f, 1f, 0f, -10f, pv, pv);
            }

            var nm = Ui.Txt(cell, it.name, 20, Color.white, TextAlignmentOptions.Center, true);
            nm.rectTransform.At(0.5f, 0f, 0f, 36f, cw - 8f, 26f);
            nm.enableAutoSizing = true; nm.fontSizeMin = 12; nm.fontSizeMax = 20;

            if (it.selected)
            {
                var ol = Ui.Img(cell, "Sel", Sprites.Outline(22, 5), Theme.Yellow, true);
                ol.rectTransform.Fill();
            }
            if (it.owned)
            {
                var t = Ui.Txt(cell, it.selected ? "SEÇİLİ" : "SAHİPSİN", 20, it.selected ? Theme.Yellow : Theme.Green, TextAlignmentOptions.Center, true);
                t.rectTransform.At(0.5f, 0f, 0f, 8f, cw - 8f, 26f);
            }
            else
            {
                bool can = GameData.D.coins >= it.price;
                var ic = Ui.Icon(cell, "coin", 24f, Color.white);
                ic.rectTransform.At(0.5f, 0f, -cw * 0.17f, 9f, 24f, 24f);
                var t = Ui.Txt(cell, it.price.ToString(), 22, can ? Color.white : Theme.Red, TextAlignmentOptions.MidlineLeft, true);
                t.rectTransform.At(0.5f, 0f, -cw * 0.17f + 18f, 8f, cw * 0.5f, 26f);
                t.rectTransform.pivot = new Vector2(0f, 0f);
                t.rectTransform.anchoredPosition = new Vector2(-cw * 0.17f + 16f, 8f);
            }

            var b = cell.gameObject.AddComponent<UIButton>();
            var cap = it;
            b.onClick = () =>
            {
                if (cap.tap != null) cap.tap();
                if (cap.owned)
                {
                    CancelPreview();
                    cap.select();
                    UIAudio.Click();
                }
                else StartPreview(cap);   // satın almadan dene: altta SATIN AL / VAZGEÇ çıkar
                RefreshGarage();
            };
        }
    }

    // ------------------------------------------------------------------ BOYA
    void TabPaint()
    {
        var d = GameData.D;
        SectionLabel("RENK", 0f);
        var colors = new List<GItem>();
        for (int i = 0; i < GameData.Colors.Length; i++)
        {
            int idx = i;
            colors.Add(new GItem
            {
                name = GameData.ColorNames[i], col = GameData.Colors[i], price = GameData.ColorPrices[i],
                owned = GameData.IsColorOwned(i), selected = d.color == i,
                buy = () => GameData.BuyColor(idx), select = () => GameData.SelectColor(idx)
            });
        }
        GridItems(31f, 50f, 6, 118f, 126f, 10f, colors);

        SectionLabel("CİLA", 486f);
        var fin = new List<GItem>();
        for (int i = 0; i < GameData.FinishNames.Length; i++)
        {
            int idx = i;
            fin.Add(new GItem
            {
                name = GameData.FinishNames[i], col = GameData.SelectedColor, price = GameData.FinishPrices[i],
                owned = GameData.IsFinishOwned(i), selected = d.finish == i,
                buy = () => GameData.BuyFinish(idx), select = () => GameData.SelectFinish(idx)
            });
        }
        GridItems(31f, 536f, 4, 178f, 110f, 10f, fin);
        HintText("Renk ve cila oyundaki araca otomatik uygulanır.", 690f);
    }

    // ------------------------------------------------------------------ JANT
    void TabRims()
    {
        var d = GameData.D;
        SectionLabel("JANT RENGİ", 0f);
        var list = new List<GItem>();
        for (int i = 0; i < Garage.RimNames.Length; i++)
        {
            int idx = i;
            string key = Garage.RimKey(i);
            list.Add(new GItem
            {
                name = Garage.RimNames[i], col = i == 0 ? Theme.Dim : Garage.Rims[i], price = Garage.RimPrices[i],
                owned = GameData.HasItem(key, Garage.RimPrices[i]), selected = d.rim == i,
                buy = () => GameData.BuyItem(key, Garage.RimPrices[idx]),
                select = () => { GameData.D.rim = idx; GameData.Save(); }
            });
        }
        GridItems(26f, 50f, 5, 144f, 150f, 12f, list);
        HintText("Jant rengi aracın tüm tekerleklerine uygulanır.", 400f);
    }

    // ------------------------------------------------------------------ CAM
    void TabGlass()
    {
        var d = GameData.D;
        SectionLabel("CAM FİLMİ", 0f);
        var list = new List<GItem>();
        for (int i = 0; i < Garage.Tints.Length; i++)
        {
            int idx = i;
            string key = Garage.TintKey(i);
            list.Add(new GItem
            {
                name = Garage.Tints[i], col = Color.Lerp(new Color(0.62f, 0.82f, 0.95f), new Color(0.04f, 0.05f, 0.07f), Garage.TintDark[i]),
                price = Garage.TintPrices[i], owned = GameData.HasItem(key, Garage.TintPrices[i]), selected = d.tint == i,
                buy = () => GameData.BuyItem(key, Garage.TintPrices[idx]),
                select = () => { GameData.D.tint = idx; GameData.Save(); }
            });
        }
        GridItems(31f, 50f, 4, 178f, 150f, 10f, list);
        HintText("Film araç camlarını koyulaştırır. İç kamerada dışarısı da kararır.", 230f);
    }

    // ------------------------------------------------------------------ IŞIK (far + neon)
    void TabLights()
    {
        var d = GameData.D;
        SectionLabel("FAR RENGİ", 0f);
        var heads = new List<GItem>();
        for (int i = 0; i < Garage.Heads.Length; i++)
        {
            int idx = i;
            string key = Garage.HeadKey(i);
            heads.Add(new GItem
            {
                name = Garage.Heads[i], col = Garage.HeadColors[i], price = Garage.HeadPrices[i],
                owned = GameData.HasItem(key, Garage.HeadPrices[i]), selected = d.head == i,
                buy = () => GameData.BuyItem(key, Garage.HeadPrices[idx]),
                select = () => { GameData.D.head = idx; GameData.Save(); }
            });
        }
        GridItems(31f, 50f, 6, 118f, 126f, 10f, heads);

        SectionLabel("NEON (ARAÇ ALTI)", 200f);
        var neons = new List<GItem>();
        for (int i = 0; i < Garage.Neons.Length; i++)
        {
            int idx = i;
            string key = Garage.NeonKey(i);
            Color c = i == 0 ? Theme.Dim : (i == Garage.Neons.Length - 1 ? new Color(0.95f, 0.6f, 1f) : Garage.NeonColors[i]);
            neons.Add(new GItem
            {
                name = Garage.Neons[i], col = c, price = Garage.NeonPrices[i],
                owned = GameData.HasItem(key, Garage.NeonPrices[i]), selected = d.neon == i,
                buy = () => GameData.BuyItem(key, Garage.NeonPrices[idx]),
                select = () => { GameData.D.neon = idx; GameData.Save(); }
            });
        }
        GridItems(31f, 250f, 4, 178f, 120f, 10f, neons);
        HintText("Farlar gece ve karanlıkta yanar. Neon her zaman görünür.", 540f);
    }

    // ------------------------------------------------------------------ KAPORTA + LED
    bool KitSupported(int i)
    {
        if (i != 3) return true;
        return Vehicles.Get(Vehicles.Selected).hoodPos.sqrMagnitude > 0.01f;
    }

    void TabKit()
    {
        var d = GameData.D;
        SectionLabel("KAPORTA PARÇALARI", 0f);
        var list = new List<GItem>();
        for (int i = 0; i < Garage.KitNames.Length; i++)
        {
            int idx = i;
            string key = Garage.KitKey(i);
            list.Add(new GItem
            {
                name = Garage.KitNames[i], col = Theme.Teal, spr = Sprites.Icon(Garage.KitIcons[i]), price = Garage.KitPrices[i],
                owned = GameData.HasItem(key, Garage.KitPrices[i]), selected = (d.kitMask & (1 << i)) != 0,
                buy = () => GameData.BuyItem(key, Garage.KitPrices[idx]),
                select = () =>
                {
                    if (!KitSupported(idx)) { UIAudio.Error(); Toast("Bu araçta kaput girişi yok.", "warning", true); return; }
                    GameData.D.kitMask ^= (1 << idx);
                    GameData.Save();
                }
            });
        }
        GridItems(31f, 50f, 4, 178f, 134f, 10f, list);

        SectionLabel("LED RENGİ (LED parçaları için)", 350f);
        for (int i = 0; i < Garage.LedColors.Length; i++)
        {
            int idx = i;
            var cell = Ui.Card(garageContent, "LC" + i, d.ledColor == i ? Theme.Card2 : Theme.Card, 18, false, true);
            cell.At(0f, 1f, 31f + i * 95f, -398f, 86f, 66f);
            Color c = i == Garage.LedColors.Length - 1 ? new Color(0.95f, 0.6f, 1f) : Garage.LedColors[i];
            var sw = Ui.Img(cell, "Sw", Sprites.Circle(), c);
            sw.rectTransform.At(0.5f, 0.5f, 0f, 0f, 44f, 44f);
            if (d.ledColor == i)
            {
                var ol = Ui.Img(cell, "Sel", Sprites.Outline(18, 5), Theme.Yellow, true);
                ol.rectTransform.Fill();
            }
            var b = cell.gameObject.AddComponent<UIButton>();
            b.onClick = () => { GameData.D.ledColor = idx; GameData.Save(); UIAudio.Click(); RefreshGarage(); };
        }
        HintText("Parçaya tıkla: tak / çıkar. Çatı LED bar ve ön LED şerit gerçekten ışık verir.", 490f);
    }

    // ------------------------------------------------------------------ STİKER
    bool ZoneSupported(int zone)
    {
        return zone != 0 || Vehicles.Get(Vehicles.Selected).hoodPos.sqrMagnitude > 0.01f;
    }

    void AddDecal(int design)
    {
        var list = GameData.D.decals;
        if (list.Count >= Garage.MaxDecals) { Toast("En fazla " + Garage.MaxDecals + " stiker.", "warning", true); return; }
        var dp = new DecalPlace();
        dp.design = design;
        dp.color = list.Count > 0 ? list[list.Count - 1].color : 0;
        dp.zone = ZoneSupported(0) ? 0 : 2;
        dp.size = 1f;
        list.Add(dp);
        decalSel = list.Count - 1;
        GameData.Save();
        if (MapRuntime.I != null) { MapRuntime.I.RefreshCarLook(); MapRuntime.I.GarageFaceZone(dp.zone); }
    }

    DecalPlace SelDecal()
    {
        var list = GameData.D.decals;
        return decalSel >= 0 && decalSel < list.Count ? list[decalSel] : null;
    }

    void DecalChanged(bool full)
    {
        GameData.Save();
        if (MapRuntime.I == null) return;
        if (full) MapRuntime.I.RefreshCarLook(); else MapRuntime.I.RefreshDecals();
    }

    void TabDecals()
    {
        var d = GameData.D;
        if (decalSel >= d.decals.Count) decalSel = d.decals.Count - 1;

        SectionLabel("STİKERLERİM (" + d.decals.Count + "/" + Garage.MaxDecals + ")", 0f);
        for (int i = 0; i < Garage.MaxDecals; i++)
        {
            int idx = i;
            bool has = i < d.decals.Count;
            var cell = Ui.Card(garageContent, "Slot" + i, has && decalSel == i ? Theme.Card2 : Theme.Card, 20, false, true);
            cell.At(0f, 1f, 31f + i * 128f, -46f, 118f, 96f);
            if (has)
            {
                var dp = d.decals[i];
                Color tc = Garage.DecalColors[Mathf.Clamp(dp.color, 0, Garage.DecalColors.Length - 1)];
                if (tc.r + tc.g + tc.b < 0.5f) tc = new Color(0.8f, 0.82f, 0.9f);
                var im = Ui.Img(cell, "Pv", Garage.DecalSprite(dp.design), tc);
                im.preserveAspect = true;
                im.rectTransform.At(0.5f, 1f, 0f, -8f, 54f, 54f);
                var zt = Ui.Txt(cell, Garage.ZoneNames[Mathf.Clamp(dp.zone, 0, 3)], 18, Theme.Dim, TextAlignmentOptions.Center, true);
                zt.rectTransform.At(0.5f, 0f, 0f, 8f, 110f, 24f);
                if (decalSel == i)
                {
                    var ol = Ui.Img(cell, "Sel", Sprites.Outline(20, 5), Theme.Yellow, true);
                    ol.rectTransform.Fill();
                }
                var b = cell.gameObject.AddComponent<UIButton>();
                b.onClick = () =>
                {
                    CancelPreview();
                    decalSel = idx;
                    UIAudio.Click();
                    var sd = SelDecal();
                    if (sd != null && MapRuntime.I != null) MapRuntime.I.GarageFaceZone(sd.zone);
                    RefreshGarage();
                };
            }
            else
            {
                var pl = Ui.Txt(cell, "+", 44, new Color(1f, 1f, 1f, 0.25f), TextAlignmentOptions.Center, true);
                pl.rectTransform.At(0.5f, 0.5f, 0f, 0f, 60f, 60f);
            }
        }

        SectionLabel("STİKER EKLE", 152f);
        var designs = new List<GItem>();
        for (int i = 0; i < Garage.DecalNames.Length; i++)
        {
            int idx = i;
            string key = Garage.DecalKey(i);
            designs.Add(new GItem
            {
                name = Garage.DecalNames[i], col = new Color(0.9f, 0.92f, 1f), spr = Garage.DecalSprite(i), price = Garage.DecalPrices[i],
                owned = GameData.HasItem(key, Garage.DecalPrices[i]), selected = false,
                buy = () => GameData.BuyItem(key, Garage.DecalPrices[idx]),
                select = () => AddDecal(idx)
            });
        }
        GridItems(31f, 196f, 8, 88f, 118f, 8f, designs);

        var sel = SelDecal();
        if (sel == null)
        {
            HintText("Eklediğin stikeri burada düzenlersin: yüzey seç, renk ver, sürükleyerek taşı.", 360f);
            return;
        }

        SectionLabel("SEÇİLİ STİKER", 330f);
        // yüzey
        for (int z = 0; z < 4; z++)
        {
            int zz = z;
            bool ok = ZoneSupported(z);
            var zb = Ui.Button(garageContent, Garage.ZoneNames[z], sel.zone == z ? BtnStyle.Yellow : (ok ? BtnStyle.Dark : BtnStyle.Red), 180f, 60f, () =>
            {
                if (!ok) { UIAudio.Error(); Toast("Bu araçta kaput stikeri yok.", "warning", true); return; }
                var sd = SelDecal();
                if (sd == null) return;
                sd.zone = zz; sd.u = 0f; sd.v = 0f;
                DecalChanged(false);
                if (MapRuntime.I != null) MapRuntime.I.GarageFaceZone(zz);
                RefreshGarage();
            }, null, 22);
            zb.GetComponent<RectTransform>().At(0f, 1f, 31f + z * 190f, -372f, 180f, 60f);
        }
        // renk
        for (int i = 0; i < Garage.DecalColors.Length; i++)
        {
            int idx = i;
            var cell = Ui.Card(garageContent, "DC" + i, sel.color == i ? Theme.Card2 : Theme.Card, 18, false, true);
            cell.At(0f, 1f, 31f + i * 95f, -444f, 86f, 66f);
            var sw = Ui.Img(cell, "Sw", Sprites.Circle(), Garage.DecalColors[i]);
            sw.rectTransform.At(0.5f, 0.5f, 0f, 0f, 44f, 44f);
            if (sel.color == i)
            {
                var ol = Ui.Img(cell, "Sel", Sprites.Outline(18, 5), Theme.Yellow, true);
                ol.rectTransform.Fill();
            }
            var b = cell.gameObject.AddComponent<UIButton>();
            b.onClick = () => { var sd = SelDecal(); if (sd != null) { sd.color = idx; DecalChanged(true); UIAudio.Click(); RefreshGarage(); } };
        }
        // boyut / dönüş / taşı / sil
        float bw = 144f, gx = 10f, by = 524f;
        var small = Ui.Button(garageContent, "KÜÇÜLT", BtnStyle.Dark, bw, 70f, () => { var sd = SelDecal(); if (sd != null) { sd.size = Mathf.Clamp(sd.size - 0.15f, 0.4f, 2.5f); DecalChanged(false); } }, null, 22);
        small.GetComponent<RectTransform>().At(0f, 1f, 26f, -by, bw, 70f);
        var big = Ui.Button(garageContent, "BÜYÜT", BtnStyle.Dark, bw, 70f, () => { var sd = SelDecal(); if (sd != null) { sd.size = Mathf.Clamp(sd.size + 0.15f, 0.4f, 2.5f); DecalChanged(false); } }, null, 22);
        big.GetComponent<RectTransform>().At(0f, 1f, 26f + (bw + gx), -by, bw, 70f);
        var rot = Ui.Button(garageContent, "DÖNDÜR", BtnStyle.Dark, bw, 70f, () => { var sd = SelDecal(); if (sd != null) { sd.rot = Mathf.Repeat(sd.rot + 15f, 360f); DecalChanged(false); } }, null, 22);
        rot.GetComponent<RectTransform>().At(0f, 1f, 26f + (bw + gx) * 2f, -by, bw, 70f);
        var mv = Ui.Button(garageContent, garageMove ? "TAŞI: AÇIK" : "TAŞI: KAPALI", garageMove ? BtnStyle.Green : BtnStyle.Blue, bw, 70f, () => { garageMove = !garageMove; RefreshGarage(); }, null, 20);
        mv.GetComponent<RectTransform>().At(0f, 1f, 26f + (bw + gx) * 3f, -by, bw, 70f);
        var del = Ui.Button(garageContent, "SİL", BtnStyle.Red, bw, 70f, () =>
        {
            if (decalSel >= 0 && decalSel < GameData.D.decals.Count)
            {
                GameData.D.decals.RemoveAt(decalSel);
                decalSel = -1;
                garageMove = false;
                DecalChanged(true);
                UIAudio.Click();
                RefreshGarage();
            }
        }, null, 22);
        del.GetComponent<RectTransform>().At(0f, 1f, 26f + (bw + gx) * 4f, -by, bw, 70f);
        HintText(garageMove ? "Taşıma açık: arabanın üstünde sürükle, stiker kayar." : "Taşıma kapalıyken sürüklersen araç döner (tekerlekle yakınlaş).", 610f);
    }

    // ------------------------------------------------------------------ KORNA
    void TabHorns()
    {
        var d = GameData.D;
        SectionLabel("KORNA SESİ", 0f);
        const float cw = 252f, ch = 172f, gap = 12f, x0 = 26f, y0 = 50f;
        for (int i = 0; i < Garage.HornNames.Length; i++)
        {
            int idx = i;
            int price = Garage.HornPrices[i];
            string key = Garage.HornKey(i);
            bool owned = GameData.HasItem(key, price);
            bool sel = d.horn == i;
            int col = i % 3, row = i / 3;
            var cell = Ui.Card(garageContent, "Horn" + i, sel ? Theme.Card2 : Theme.Card, 22, false, true);
            cell.At(0f, 1f, x0 + col * (cw + gap), -(y0 + row * (ch + gap)), cw, ch);

            var nm = Ui.Txt(cell, Garage.HornNames[i], 24, Color.white, TextAlignmentOptions.Center, true);
            nm.rectTransform.At(0.5f, 1f, 0f, -12f, cw - 16f, 30f);
            nm.enableAutoSizing = true; nm.fontSizeMin = 14; nm.fontSizeMax = 24;
            var inf = Ui.Txt(cell, Garage.HornInfo[i], 15, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.Center, false);
            inf.rectTransform.At(0.5f, 1f, 0f, -44f, cw - 20f, 40f);
            inf.enableAutoSizing = true; inf.fontSizeMin = 11; inf.fontSizeMax = 15;

            // önizleme / çal düğmesi
            var play = Ui.IconButton(cell, "sound", 62f, BtnStyle.Teal, () => { CancelPreview(); UIAudio.CarHorn(idx); });
            play.GetComponent<RectTransform>().At(0f, 0f, 14f, 14f, 62f, 62f);

            // satın al / kullan / aktif
            UIButton act;
            if (sel)
                act = Ui.Button(cell, "AKTİF", BtnStyle.Dark, 150f, 62f, () => { }, "check", 24);
            else if (owned)
                act = Ui.Button(cell, "KULLAN", BtnStyle.Green, 150f, 62f, () =>
                {
                    CancelPreview();
                    GameData.D.horn = idx; GameData.Save();
                    UIAudio.Click(); UIAudio.CarHorn(idx);
                    RefreshGarage();
                }, null, 26);
            else
            {
                bool can = d.coins >= price;
                act = Ui.Button(cell, price.ToString(), can ? BtnStyle.Yellow : BtnStyle.Red, 150f, 62f, () =>
                {
                    CancelPreview();
                    if (GameData.BuyItem(key, price))
                    {
                        GameData.D.horn = idx; GameData.Save();
                        Bought(Garage.HornNames[idx]);
                        UIAudio.CarHorn(idx);
                    }
                    else { UIAudio.Error(); Toast("Yetersiz altın!", "coin", true); }
                    RefreshGarage();
                }, "coin", 26);
            }
            act.GetComponent<RectTransform>().At(1f, 0f, -14f, 14f, 150f, 62f);

            if (sel)
            {
                var ol = Ui.Img(cell, "Sel", Sprites.Outline(22, 5), Theme.Yellow, true);
                ol.rectTransform.Fill();
            }
        }
        float hy = y0 + ((Garage.HornNames.Length + 2) / 3) * (ch + gap) + 4f;
        HintText("Çal düğmesiyle satın almadan dinle. Oyunda H tuşu / korna düğmesi ile çalar.", hy);
        HintText("Seçili: " + Garage.HornNames[Mathf.Clamp(d.horn, 0, Garage.HornNames.Length - 1)] + (d.horn == 0 ? " (ücretsiz)" : ""), hy + 38f);
    }

    // ------------------------------------------------------------------ TUNİNG
    void TabTune()
    {
        SectionLabel("PERFORMANS", 0f);
        string[] effect =
        {
            "Seviye başına +%12 güç, +%5 azami hız",
            "Seviye başına +%20 fren gücü, daha iyi tutuş",
            "Seviye başına daha iyi yol tutuş ve viraj"
        };
        for (int k = 0; k < 3; k++)
        {
            int kind = k;
            int lv = GameData.TuneLevel(k);
            var card = Ui.Card(garageContent, "Tune" + k, Theme.Card, 26, false, true);
            card.At(0f, 1f, 26f, -(54f + k * 220f), 768f, 204f);

            var nm = Ui.Txt(card, Garage.TuneNames[k], 38, Color.white, TextAlignmentOptions.MidlineLeft, true);
            nm.rectTransform.At(0f, 1f, 28f, -18f, 400f, 50f);
            var info = Ui.Txt(card, Garage.TuneInfo[k], 24, Theme.Dim, TextAlignmentOptions.MidlineLeft, false);
            info.rectTransform.At(0f, 1f, 28f, -68f, 480f, 32f);
            var ef = Ui.Txt(card, effect[k], 22, Theme.Teal, TextAlignmentOptions.MidlineLeft, false);
            ef.rectTransform.At(0f, 1f, 28f, -100f, 480f, 30f);

            for (int i = 0; i < 3; i++)
            {
                var pip = Ui.Img(card, "Pip" + i, Sprites.Circle(), i < lv ? Theme.Yellow : new Color(1f, 1f, 1f, 0.15f));
                pip.rectTransform.At(0f, 0f, 36f + i * 62f, 24f, 46f, 46f);
            }

            bool max = lv >= 3;
            int price = max ? 0 : Garage.TunePrices[lv];
            var btn = Ui.Button(card, max ? "EN ÜST" : "YÜKSELT  " + price, max ? BtnStyle.Dark : (GameData.D.coins >= price ? BtnStyle.Green : BtnStyle.Blue),
                240f, 84f, () =>
                {
                    if (GameData.BuyTune(kind)) { UIAudio.Unlock(); Toast(Garage.TuneNames[kind] + " yükseltildi!", "check"); }
                    else { UIAudio.Error(); Toast("Yetersiz altın!", "coin", true); }
                    RefreshGarage();
                }, max ? null : "coin", 28);
            btn.GetComponent<RectTransform>().At(1f, 0.5f, -24f, 0f, 240f, 84f);
            btn.interactable = !max;
        }
    }

    // ------------------------------------------------------------------ PLAKA
    void TabPlate()
    {
        SectionLabel("PLAKA", 0f);
        try { if (MapRuntime.I != null) MapRuntime.I.GarageFaceZone(3); } catch (Exception) { }   // kamera aracın arkasına bakar
        var inp = Ui.Input(garageContent, 560f, 96f, "34 DLM 034", GameData.D.plate, 12);
        inp.GetComponent<RectTransform>().At(0f, 1f, 32f, -60f, 560f, 96f);
        inp.onValueChanged.AddListener(v =>
        {
            string up = v.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
            if (up != v) { inp.text = up; return; }
            GameData.D.plate = up;
            if (plateTxt != null) plateTxt.text = up.Length == 0 ? "—" : up;
            try { if (MapRuntime.I != null) MapRuntime.I.RefreshCarLook(); } catch (Exception) { }
        });
        inp.onEndEdit.AddListener(v => { GameData.Save(); });
        var rnd = Ui.Button(garageContent, "", BtnStyle.Blue, 130f, 96f, () =>
        {
            string pl = UnityEngine.Random.Range(1, 82).ToString("00") + " " + (char)('A' + UnityEngine.Random.Range(0, 26)) + (char)('A' + UnityEngine.Random.Range(0, 26)) + (char)('A' + UnityEngine.Random.Range(0, 26)) + " " + UnityEngine.Random.Range(100, 999);
            inp.text = pl;
            GameData.Save();
        }, "restart", 30);
        rnd.GetComponent<RectTransform>().At(1f, 1f, -32f, -60f, 130f, 96f);
        HintText("Plakayı yaz ya da yandaki düğmeyle rastgele üret.", 180f);
    }
}
