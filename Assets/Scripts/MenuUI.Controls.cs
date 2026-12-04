using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Kontroller ekranı: klavye / ok tuşları / direksiyon / eğim seçimi, canlı önizleme, boyut-saydamlık-hassasiyet ayarları.</summary>
public partial class MenuUI
{
    RectTransform ctrlHolder, ctrlKeyNote;
    readonly List<Image> ctrlSel = new List<Image>();
    float ctrlRebuildAt = -1f;

    // Tasarım alanı: tüm öğeler 1920 birim genişlik x ~1060 birim yükseklikte, sol/sağ/üst köşelere mutlak koordinatla yerleştirilmiş.
    // Tuval 1920x1080 / match 0.5 olduğundan 20:9 gibi geniş telefonlarda mantıksal yükseklik ~966'ya düşer (alt kısım ekran dışında kalıyordu);
    // ekran ayrıca güvenli alanı (çentik / köşeler) hiç hesaba katmıyordu. Çözüm: başlık sabit, geri kalan tasarım alanı güvenli alana oturan
    // bir kaydırma alanında; dar ekranda tasarım genişliğe göre (en çok 0,5'e kadar) ölçeklenir, sığıyorsa kaydırma kapalı kalır (masaüstü aynı).
    const float CtrlDesignW = 1920f, CtrlDesignH = 1060f, CtrlHeaderH = 130f;

    void BuildControls(RectTransform page)
    {
        float cs = Mathf.Sqrt((Screen.width / 1920f) * (Screen.height / 1080f));     // CanvasScaler: 1920x1080, match 0.5
        if (cs <= 0.001f) cs = 1f;
        float W = Screen.width / cs, H = Screen.height / cs;
        Rect sa = Screen.safeArea;
        float insL = 0f, insR = 0f, insT = 0f, insB = 0f;
        if (Screen.width > 0 && Screen.height > 0 && sa.width > 1f && sa.height > 1f)
        {
            insL = sa.xMin / cs; insR = (Screen.width - sa.xMax) / cs; insT = (Screen.height - sa.yMax) / cs; insB = sa.yMin / cs;
        }

        var safe = Ui.NewRt("Safe", page);
        safe.anchorMin = Vector2.zero; safe.anchorMax = Vector2.one;
        safe.offsetMin = new Vector2(insL, insB); safe.offsetMax = new Vector2(-insR, -insT);
        float availW = Mathf.Max(100f, W - insL - insR), availH = Mathf.Max(100f, H - insT - insB);

        Header(safe, "KONTROLLER", false);

        float sk = Mathf.Clamp(availW / CtrlDesignW, 0.5f, 1f);
        float viewH = Mathf.Max(100f, availH - CtrlHeaderH);
        float contentH = (CtrlDesignH - CtrlHeaderH) * sk;

        var vp = Ui.NewRt("CtrlView", safe);
        vp.anchorMin = Vector2.zero; vp.anchorMax = Vector2.one;
        vp.offsetMin = Vector2.zero; vp.offsetMax = new Vector2(0f, -CtrlHeaderH);
        vp.gameObject.AddComponent<RectMask2D>();
        var hit = vp.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;

        var content = Ui.NewRt("CtrlContent", vp);
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, contentH);

        var design = Ui.NewRt("CtrlDesign", content);
        design.anchorMin = design.anchorMax = new Vector2(0f, 1f);
        design.pivot = new Vector2(0f, 1f);
        design.sizeDelta = new Vector2(availW / sk, CtrlDesignH);                  // sk = 1 iken genişlik tuvale eşit: sağa çapalılar sağda kalır
        design.localScale = new Vector3(sk, sk, 1f);
        design.anchoredPosition = new Vector2(0f, CtrlHeaderH * sk);               // orijinal y koordinatları (sayfa üstünden) korunur

        var sr = vp.gameObject.AddComponent<ScrollRect>();
        sr.viewport = vp;
        sr.content = content;
        sr.horizontal = false;
        sr.vertical = contentH > viewH + 1f;
        sr.movementType = ScrollRect.MovementType.Elastic;
        sr.scrollSensitivity = 45f;
        sr.inertia = true;
        sr.decelerationRate = 0.12f;

        var p = design;
        var d = GameData.D;
        ctrlSel.Clear();

        // ---------------- sol: kontrol tipi
        var l0 = Ui.Txt(p, "KONTROL TİPİ", 32, Theme.Yellow, TextAlignmentOptions.MidlineLeft, true);
        l0.rectTransform.At(0f, 1f, 50f, -150f, 600f, 44f);
        string[] names = { "KLAVYE", "OK TUŞLARI", "DİREKSİYON", "EĞİM" };
        string[] descs = { "W A S D, gamepad", "Sol/sağ ok düğmeleri", "Ekrandaki direksiyon", "Telefonu yan çevir" };
        string[] icons = { "keyboard", "arrows", "wheel", "phone" };
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            int col = i % 2, row = i / 2;
            var card = Ui.Card(p, "Scheme" + i, Theme.Card, 30);
            card.At(0f, 1f, 40f + col * 450f, -200f - row * 206f, 430f, 190f);
            var ic = Ui.Icon(card, icons[i], 84f, i == GameData.Ctrl ? Theme.Yellow : Color.white);
            ic.rectTransform.At(0f, 0.5f, 26f, 18f, 84f, 84f);
            var nm = Ui.Txt(card, names[i], 34, Color.white, TextAlignmentOptions.MidlineLeft, true);
            nm.rectTransform.At(0f, 1f, 130f, -34f, 290f, 46f);
            var ds = Ui.Txt(card, descs[i], 24, Theme.Dim, TextAlignmentOptions.MidlineLeft, true, true);
            ds.rectTransform.At(0f, 1f, 130f, -86f, 280f, 76f);
            var ol = Ui.Img(card, "Sel", Sprites.Outline(30, 6), Theme.Yellow, true);
            ol.rectTransform.Fill();
            ol.color = new Color(Theme.Yellow.r, Theme.Yellow.g, Theme.Yellow.b, i == GameData.Ctrl ? 1f : 0f);
            ctrlSel.Add(ol);
            var bt = card.gameObject.AddComponent<UIButton>();
            bt.onClick = () =>
            {
                GameData.Ctrl = idx;
                GameData.Save();
                for (int k = 0; k < ctrlSel.Count; k++)
                    ctrlSel[k].color = new Color(Theme.Yellow.r, Theme.Yellow.g, Theme.Yellow.b, k == idx ? 1f : 0f);
                RebuildCtrlPreview();
            };
        }

        // ---------------- sol: kamera
        var l1 = Ui.Txt(p, "KAMERA", 32, Theme.Yellow, TextAlignmentOptions.MidlineLeft, true);
        l1.rectTransform.At(0f, 1f, 50f, -622f, 600f, 44f);
        string[] cn = { "TAKİP", "UZAK", "YÜKSEK", "KAPUT", "KABİN", "SİNEMA" };
        var camBtns = new UIButton[6];
        for (int i = 0; i < 6; i++)
        {
            int idx = i;
            camBtns[i] = Ui.Button(p, cn[i], d.camMode == i ? BtnStyle.Yellow : BtnStyle.Dark, 142f, 84f, () =>
            {
                GameData.D.camMode = idx;
                GameData.Save();
                for (int k = 0; k < camBtns.Length; k++) camBtns[k].SetStyle(k == idx ? BtnStyle.Yellow : BtnStyle.Dark);
            }, null, 22);
            camBtns[i].GetComponent<RectTransform>().At(0f, 1f, 40f + i * 150f, -672f, 142f, 84f);
        }

        // ---------------- sol: anahtarlar
        SwitchCard(p, 0, 0, "Solak düzen", d.leftHanded, v => { GameData.D.leftHanded = v; GameData.Save(); RebuildCtrlPreview(); });
        SwitchCard(p, 1, 0, "Otomatik gaz", d.autoGas, v => { GameData.D.autoGas = v; GameData.Save(); });
        SwitchCard(p, 0, 1, "Titreşim", d.haptics, v => { GameData.D.haptics = v; GameData.Save(); });
        SwitchCard(p, 1, 1, "Harita dönsün", d.mapRotate, v => { GameData.D.mapRotate = v; GameData.Save(); });

        // ---------------- sağ: önizleme
        var frame = Ui.Card(p, "PreviewFrame", Theme.Bg1, 30);
        frame.At(1f, 1f, -40f, -150f, 960f, 540f);
        var clip = Ui.NewRt("Clip", frame);
        clip.Fill(6f, 6f, 6f, 6f);
        clip.gameObject.AddComponent<RectMask2D>();
        var bgImg = Ui.Img(clip, "Sky", Sprites.White(), Color.white);
        bgImg.rectTransform.Fill();
        bgImg.gameObject.AddComponent<UIGradient>().Set(new Color(0.35f, 0.55f, 0.9f), new Color(0.12f, 0.2f, 0.45f));
        var roadImg = Ui.Img(clip, "Road", Sprites.White(), new Color(0.12f, 0.13f, 0.2f));
        roadImg.rectTransform.StretchX(0f, 0f, 150f);
        roadImg.rectTransform.pivot = new Vector2(0.5f, 0f);

        // 1920x1080 mantıksal alan, 0.5 ölçekle 960x540'a sığar
        ctrlHolder = Ui.NewRt("Holder", clip);
        ctrlHolder.anchorMin = ctrlHolder.anchorMax = new Vector2(0.5f, 0.5f);
        ctrlHolder.pivot = new Vector2(0.5f, 0.5f);
        ctrlHolder.sizeDelta = new Vector2(1920f, 1080f);
        ctrlHolder.anchoredPosition = Vector2.zero;
        ctrlHolder.localScale = Vector3.one * 0.495f;

        ctrlKeyNote = Ui.NewRt("KeyNote", clip);
        ctrlKeyNote.Fill();
        var kic = Ui.Icon(ctrlKeyNote, "keyboard", 130f, Color.white);
        kic.rectTransform.At(0.5f, 0.5f, 0f, 70f, 130f, 130f);
        var ktx = Ui.Txt(ctrlKeyNote, "W / S  Gaz - Fren\nA / D  Direksiyon\nBoşluk  El freni   •   H  Korna", 30, Color.white, TextAlignmentOptions.Center, true, true);
        ktx.rectTransform.At(0.5f, 0.5f, 0f, -80f, 760f, 140f);

        var ptag = Ui.Txt(p, "CANLI ÖNİZLEME", 24, Theme.Dim, TextAlignmentOptions.MidlineRight, true);
        ptag.rectTransform.At(1f, 1f, -50f, -394f, 400f, 30f);
        RebuildCtrlPreview();

        // ---------------- sağ: kaydırıcılar
        var sc = Ui.Card(p, "Sliders", Theme.Card, 30);
        sc.At(1f, 1f, -40f, -720f, 960f, 320f);
        CtrlSlider(sc, 0, "Düğme boyutu", Mathf.InverseLerp(0.6f, 1.5f, d.ctrlScale), v => { GameData.D.ctrlScale = Mathf.Lerp(0.6f, 1.5f, v); QueueRebuild(); });
        CtrlSlider(sc, 1, "Saydamlık", Mathf.InverseLerp(0.3f, 1f, d.ctrlOpacity), v => { GameData.D.ctrlOpacity = Mathf.Lerp(0.3f, 1f, v); QueueRebuild(); });
        CtrlSlider(sc, 2, "Direksiyon hassasiyeti", Mathf.InverseLerp(0.5f, 1.6f, d.steerSens), v => { GameData.D.steerSens = Mathf.Lerp(0.5f, 1.6f, v); QueueRebuild(); });

        tickers.Add(() =>
        {
            if (ctrlRebuildAt > 0f && Time.unscaledTime >= ctrlRebuildAt)
            {
                ctrlRebuildAt = -1f;
                GameData.Save();
                RebuildCtrlPreview();
            }
        });
    }

    void QueueRebuild() { ctrlRebuildAt = Time.unscaledTime + 0.15f; }

    void RebuildCtrlPreview()
    {
        if (ctrlHolder == null) return;
        for (int i = ctrlHolder.childCount - 1; i >= 0; i--) Destroy(ctrlHolder.GetChild(i).gameObject);
        bool kb = GameData.Ctrl == 0;
        if (ctrlKeyNote != null) ctrlKeyNote.gameObject.SetActive(kb);
        ctrlHolder.gameObject.SetActive(!kb);
        if (!kb) TouchControls.Create(ctrlHolder, true);
    }

    void SwitchCard(RectTransform p, int col, int row, string label, bool value, Action<bool> changed)
    {
        var c = Ui.Card(p, "Sw", Theme.Card, 26);
        c.At(0f, 1f, 40f + col * 450f, -780f - row * 100f, 430f, 88f);
        var t = Ui.Txt(c, label, 30, Color.white, TextAlignmentOptions.MidlineLeft, true);
        t.rectTransform.At(0f, 0.5f, 26f, 0f, 260f, 50f);
        var sw = Ui.Switch(c, value, changed);
        sw.GetComponent<RectTransform>().At(1f, 0.5f, -22f, 0f, 100f, 52f);
    }

    void CtrlSlider(RectTransform card, int i, string label, float value01, Action<float> changed)
    {
        float y = -30f - i * 98f;
        var l = Ui.Txt(card, label, 30, Color.white, TextAlignmentOptions.MidlineLeft, true);
        l.rectTransform.At(0f, 1f, 36f, y, 340f, 56f);
        var pct = Ui.Txt(card, Mathf.RoundToInt(value01 * 100f) + "%", 28, Theme.Yellow, TextAlignmentOptions.MidlineRight, true);
        pct.rectTransform.At(1f, 1f, -30f, y, 100f, 56f);
        var s = Ui.SliderBar(card, 420f, value01, v => { pct.text = Mathf.RoundToInt(v * 100f) + "%"; changed(v); });
        s.GetComponent<RectTransform>().At(1f, 1f, -140f, y - 4f, 420f, 48f);
    }
}
