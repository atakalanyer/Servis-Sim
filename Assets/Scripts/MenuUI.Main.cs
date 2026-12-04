using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Ana menü ekranları: giriş, profil, ana sayfa, mod seçimi, bölüm haritası, günlük ödül.</summary>
public partial class MenuUI
{
    static bool dailyPrompted;
    int selLevel = 1;
    RectTransform levelDetail;

    // ------------------------------------------------------------------ yardımcılar
    RectTransform Avatar(Transform parent, float size, int idx, string name)
    {
        var rt = Ui.NewRt("Avatar", parent);
        rt.sizeDelta = new Vector2(size, size);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = size;
        le.preferredHeight = size;
        Color c = GameData.AvatarColors[Mathf.Clamp(idx, 0, GameData.AvatarColors.Length - 1)];
        var ring = Ui.Img(rt, "Ring", Sprites.Circle(), Color.white);
        ring.rectTransform.Fill();
        var fill = Ui.Img(rt, "Fill", Sprites.Circle(), c);
        fill.rectTransform.Fill(size * 0.05f, size * 0.05f, size * 0.05f, size * 0.05f);
        fill.gameObject.AddComponent<UIGradient>().Set(Color.Lerp(c, Color.white, 0.35f), Color.Lerp(c, Color.black, 0.25f));
        string ch = string.IsNullOrEmpty(name) ? "?" : name.Trim().Substring(0, 1).ToUpper(new System.Globalization.CultureInfo("tr-TR"));
        var t = Ui.Txt(rt, ch, Mathf.RoundToInt(size * 0.52f), Theme.Ink, TextAlignmentOptions.Center, true);
        t.rectTransform.Fill();
        t.name = "Initial";
        return rt;
    }

    void Dot(Transform parent, int n)
    {
        var d = Ui.Img(parent, "Badge", Sprites.Circle(), Theme.Red);
        d.rectTransform.At(1f, 1f, 10f, 10f, 42f, 42f);
        var ol = Ui.Img(d.rectTransform, "Ol", Sprites.Ring(24), Color.white);
        ol.rectTransform.Fill();
        var t = Ui.Txt(d.rectTransform, n > 9 ? "9+" : n.ToString(), 26, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Fill();
    }

    UIButton MenuIcon(RectTransform p, float x, float y, string icon, string caption, BtnStyle st, Action a, int badge = 0)
    {
        var b = Ui.IconButton(p, icon, 104f, st, a);
        b.GetComponent<RectTransform>().At(0f, 0f, x, y, 104f, 104f);
        var t = Ui.Txt(p, caption, 24, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.At(0f, 0f, x - 20f, y - 40f, 144f, 34f);
        if (badge > 0) Dot(b.transform, badge);
        return b;
    }

    // ------------------------------------------------------------------ giriş
    void BuildIntro(RectTransform p)
    {
        bool d3 = use3D;
        var glow = Ui.Glow(p, new Color(1f, 0.75f, 0.2f, 0.28f), 1500f);
        glow.rectTransform.At(0.5f, 0.5f, 0f, 120f, 1500f, 1500f);
        var glowCg = glow.gameObject.AddComponent<CanvasGroup>();
        glowCg.alpha = 0f;
        UITween.Fade(glowCg, 1f, 1.4f, null, 0.2f);

        // harfler tek tek düşer
        string word = "SERVİS";
        float cw = 150f, x0 = -(word.Length - 1) * cw * 0.5f;
        var letters = new List<RectTransform>();
        for (int i = 0; i < word.Length; i++)
        {
            var l = Ui.Txt(p, word.Substring(i, 1), 210, Theme.Yellow, TextAlignmentOptions.Center, true);
            l.rectTransform.At(0.5f, 0.5f, x0 + i * cw, d3 ? 250f : 330f, 170f, 240f);
            UITween.Slide(l.rectTransform, new Vector2(x0 + i * cw, 900f), new Vector2(x0 + i * cw, d3 ? 250f : 330f), 0.7f, 0.15f + i * 0.09f);
            UITween.Pop(l.transform, 0.5f, 0.6f, 0.15f + i * 0.09f);
            letters.Add(l.rectTransform);
        }
        var t2 = Ui.Txt(p, "SİMÜLATÖR", 118, Color.white, TextAlignmentOptions.Center, true);
        t2.rectTransform.At(0.5f, 0.5f, 0f, d3 ? 100f : 190f, 1400f, 150f);
        var t2g = t2.gameObject.AddComponent<CanvasGroup>();
        t2g.alpha = 0f;
        UITween.Fade(t2g, 1f, 0.6f, null, 1.0f);
        UITween.Pop(t2.transform, 0.6f, 0.4f, 1.0f);

        var line = Ui.Img(p, "Line", Sprites.White(), Theme.Yellow);
        line.rectTransform.At(0.5f, 0.5f, 0f, d3 ? 20f : 100f, 10f, 6f);
        float lineBorn = Time.unscaledTime + 1.2f;

        if (!d3)
        {
            var bus = BusView.Create(p, 820f, GameData.SelectedColor, GameData.D.finish);
            bus.spin = 320f;
            var brt = bus.GetComponent<RectTransform>();
            brt.At(0.5f, 0.5f, 0f, -120f, 820f, 410f);
            UITween.Slide(brt, new Vector2(-1900f, -120f), new Vector2(0f, -120f), 1.1f, 0.2f);
        }

        var tap = Ui.Txt(p, GameData.TouchScheme ? "BAŞLAMAK İÇİN DOKUN" : "BAŞLAMAK İÇİN TIKLA", 46, Color.white, TextAlignmentOptions.Center, true);
        tap.rectTransform.At(0.5f, 0f, 0f, 90f, 1200f, 70f);
        var ver = Ui.Txt(p, GameConfig.Version + "  •  Unity", 26, Theme.Dim, TextAlignmentOptions.Center, true);
        ver.rectTransform.At(0.5f, 0f, 0f, 30f, 900f, 36f);

        var hit = Ui.Img(p, "Hit", Sprites.White(), new Color(0f, 0f, 0f, 0f), false, true);
        hit.rectTransform.Fill();
        var b = hit.gameObject.AddComponent<UIButton>();
        b.silent = true;
        b.hoverScale = 1f;
        b.onClick = IntroNext;
        float born = Time.unscaledTime;
        tickers.Add(() =>
        {
            if (line != null)
            {
                float k = Mathf.Clamp01((Time.unscaledTime - lineBorn) / 0.7f);
                line.rectTransform.sizeDelta = new Vector2(UITween.OutCubic(k) * 900f, 6f);
            }
            if (tap != null)
            {
                float a = Mathf.Clamp01((Time.unscaledTime - born - 1.6f) / 0.5f);
                tap.color = new Color(1f, 1f, 1f, a * (0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3.2f)));
            }
            if (cur == MenuScreen.Intro && Time.unscaledTime - born > 0.8f && UIInput.AnyKeyDown()) IntroNext();
        });
    }

    void IntroNext()
    {
        if (transitioning || cur != MenuScreen.Intro) return;
        introSeen = true;
        UIAudio.Go();
        Go(GameData.HasProfile ? MenuScreen.Home : MenuScreen.Login, false);
    }

    // ------------------------------------------------------------------ profil oluştur
    void BuildLogin(RectTransform p)
    {
        var card = Ui.Card(p, "LoginCard", Theme.Bg1, 40);
        card.At(0.5f, 0.5f, 0f, 0f, 980f, 800f);
        UITween.Pop(card, 0.4f, 0.9f);

        var title = Ui.Txt(card, "PROFİL OLUŞTUR", 64, Theme.Yellow, TextAlignmentOptions.Center, true);
        title.rectTransform.At(0.5f, 1f, 0f, -34f, 900f, 90f);
        var sub = Ui.Txt(card, "Şoför adını yaz ve bir renk seç", 32, Theme.Dim, TextAlignmentOptions.Center, true);
        sub.rectTransform.At(0.5f, 1f, 0f, -120f, 900f, 44f);

        int sel = 0;
        var av = Avatar(card, 170f, sel, "?");
        av.At(0.5f, 1f, 0f, -186f, 170f, 170f);
        TMP_Text initial = av.Find("Initial").GetComponent<TMP_Text>();
        var fillImg = av.Find("Fill").GetComponent<Image>();
        var fillGrad = av.Find("Fill").GetComponent<UIGradient>();

        var input = Ui.Input(card, 700f, 100f, "Adın nedir?", "", 14);
        input.GetComponent<RectTransform>().At(0.5f, 1f, 0f, -388f, 700f, 100f);

        // renk seçici
        var colors = Ui.HBox(card, "Colors", 22f);
        colors.At(0.5f, 1f, 0f, -520f, 800f, 90f);
        var rings = new List<Image>();
        for (int i = 0; i < GameData.AvatarColors.Length; i++)
        {
            int idx = i;
            Color c = GameData.AvatarColors[i];
            var cell = Ui.NewRt("C" + i, colors);
            cell.sizeDelta = new Vector2(88f, 88f);
            var le = cell.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 88f;
            le.preferredHeight = 88f;
            var ring = Ui.Img(cell, "Ring", Sprites.Circle(), Color.white, false, true);
            ring.rectTransform.Fill();
            ring.color = new Color(1f, 1f, 1f, i == 0 ? 1f : 0f);
            rings.Add(ring);
            var dot = Ui.Img(cell, "Dot", Sprites.Circle(), c);
            dot.rectTransform.Fill(8f, 8f, 8f, 8f);
            var bt = cell.gameObject.AddComponent<UIButton>();
            bt.onClick = () =>
            {
                sel = idx;
                for (int k = 0; k < rings.Count; k++) rings[k].color = new Color(1f, 1f, 1f, k == idx ? 1f : 0f);
                Color cc = GameData.AvatarColors[idx];
                fillImg.color = cc;
                fillGrad.Set(Color.Lerp(cc, Color.white, 0.35f), Color.Lerp(cc, Color.black, 0.25f));
            };
        }

        var bonus = Ui.Txt(card, "Hoş geldin hediyesi: +100 altın", 30, Theme.Yellow, TextAlignmentOptions.Center, true);
        bonus.rectTransform.At(0.5f, 0f, 0f, 160f, 800f, 44f);
        bool firstTime = GameData.D.games == 0 && GameData.D.coins == 0;
        bonus.gameObject.SetActive(firstTime);

        UIButton go = null;
        go = Ui.Button(card, "BAŞLA", BtnStyle.Green, 500f, 110f, () =>
        {
            string n = input.text.Trim();
            if (n.Length < 2) { Toast("Adın en az 2 harf olmalı", "warning", true); return; }
            GameData.D.name = n;
            GameData.D.avatar = sel;
            if (firstTime)
            {
                GameData.D.coins += 100;
                GameData.D.totalCoins += 100;
            }
            GameData.Save();
            UIAudio.Success();
            Toast("Hoş geldin, " + n + "!", "user");
            Go(MenuScreen.Home, false);
        }, "play", 44);
        go.GetComponent<RectTransform>().At(0.5f, 0f, 0f, 40f, 500f, 110f);
        go.SetInteractable(false);

        input.onValueChanged.AddListener(v =>
        {
            string n = v.Trim();
            go.SetInteractable(n.Length >= 2);
            initial.text = n.Length == 0 ? "?" : n.Substring(0, 1).ToUpper(new System.Globalization.CultureInfo("tr-TR"));
        });
        input.onSubmit.AddListener(v => { if (go.interactable) go.OnPointerClick(null); });
        input.Select();
        input.ActivateInputField();
    }

    // ------------------------------------------------------------------ ana sayfa
    void BuildHome(RectTransform p)
    {
        var d = GameData.D;
        int cur2, need;
        int lvl = GameData.PlayerLevel(out cur2, out need);

        // profil kartı
        var prof = Ui.Card(p, "Profile", Theme.Card, 34);
        prof.At(0f, 1f, 40f, -30f, 520f, 118f);
        var pb = prof.gameObject.AddComponent<UIButton>();
        pb.onClick = () => Go(MenuScreen.Stats);
        var av = Avatar(prof, 88f, d.avatar, d.name);
        av.At(0f, 0.5f, 18f, 0f, 88f, 88f);
        var nm = Ui.Txt(prof, d.name, 38, Color.white, TextAlignmentOptions.MidlineLeft, true);
        nm.rectTransform.At(0f, 1f, 128f, -10f, 280f, 46f);
        var lv = Ui.Txt(prof, "Seviye " + lvl, 26, Theme.Yellow, TextAlignmentOptions.MidlineRight, true);
        lv.rectTransform.At(1f, 1f, -22f, -14f, 150f, 36f);
        var xp = Ui.Bar(prof, 360f, 16f, Theme.Teal);
        xp.GetComponent<RectTransform>().At(0f, 0f, 128f, 22f, 360f, 16f);
        xp.SetInstant(0f);
        xp.Value = need <= 0 ? 0f : (float)cur2 / need;
        var xpt = Ui.Txt(prof, cur2 + " / " + need + " XP", 22, Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
        xpt.rectTransform.At(0f, 0f, 128f, 40f, 300f, 28f);

        // sağ üst sayaçlar
        var gear = Ui.IconButton(p, "gear", 80f, BtnStyle.Dark, () => Go(MenuScreen.Settings));
        gear.GetComponent<RectTransform>().At(1f, 1f, -40f, -34f, 80f, 80f);
        TMP_Text ct;
        var coin = Ui.Pill(p, "coin", Ui.Num(d.coins), Color.white, out ct, 250f, 72f);
        coin.At(1f, 1f, -140f, -38f, 250f, 72f);
        coinTxt = ct;
        shownCoins = d.coins;
        TMP_Text st;
        var star = Ui.Pill(p, "star", GameData.TotalStars().ToString(), Color.white, out st, 190f, 72f);
        star.At(1f, 1f, -410f, -38f, 190f, 72f);

        // başlık
        var t1 = Ui.Txt(p, "SERVİS", 150, Theme.Yellow, TextAlignmentOptions.Left, true);
        t1.rectTransform.At(0f, 1f, 90f, -150f, 800f, 180f);
        var t2 = Ui.Txt(p, "SİMÜLATÖR", 84, Color.white, TextAlignmentOptions.Left, true);
        t2.rectTransform.At(0f, 1f, 96f, -300f, 800f, 110f);
        var hello = Ui.Txt(p, "Hoş geldin, " + d.name + "! Bugün hangi hatta çıkıyoruz?", 30, Theme.Dim, TextAlignmentOptions.Left, true);
        hello.rectTransform.At(0f, 1f, 100f, -410f, 900f, 40f);

        // ana düğmeler
        var play = Ui.Button(p, "OYNA", BtnStyle.Yellow, 560f, 150f, () => Go(MenuScreen.Modes), "play", 76);
        play.GetComponent<RectTransform>().At(0f, 0f, 100f, 470f, 560f, 150f);
        var cont = Ui.Button(p, "DEVAM", BtnStyle.Green, 270f, 100f, QuickStart, "next", 38);
        cont.GetComponent<RectTransform>().At(0f, 0f, 100f, 340f, 270f, 100f);
        var gar = Ui.Button(p, "GARAJ", BtnStyle.Blue, 270f, 100f, () => Go(MenuScreen.Garage), "bus", 38);
        gar.GetComponent<RectTransform>().At(0f, 0f, 390f, 340f, 270f, 100f);
        var info = Ui.Txt(p, "Son seçim: " + GameData.ModeShort(d.mode) + (GameData.IsFree(d.mode) ? "" : " • Görev " + d.level), 26, Theme.Dim, TextAlignmentOptions.Left, true);
        info.rectTransform.At(0f, 0f, 104f, 296f, 560f, 34f);

        // ikon sırası
        int claimable = GameData.ClaimableMissions();
        MenuIcon(p, 100f, 170f, "flag", "Görevler", BtnStyle.Green, () => Go(MenuScreen.Missions), claimable);
        MenuIcon(p, 240f, 170f, "medal", "Başarımlar", BtnStyle.Orange, () => Go(MenuScreen.Achievements));
        MenuIcon(p, 380f, 170f, "chart", "İstatistik", BtnStyle.Blue, () => Go(MenuScreen.Stats));
        MenuIcon(p, 520f, 170f, "trophy", "Rekorlar", BtnStyle.Teal, () => Go(MenuScreen.Records));
        MenuIcon(p, 660f, 170f, "info", "Yardım", BtnStyle.Dark, () => Go(MenuScreen.HowTo));
        MenuIcon(p, 800f, 170f, "user", "Hakkında", BtnStyle.Dark, () => Go(MenuScreen.Credits));

        // günlük ödül
        bool avail = GameData.DailyAvailable;
        var daily = Ui.Card(p, "Daily", avail ? Theme.Card2 : Theme.Card, 30);
        daily.At(1f, 1f, -40f, -150f, 440f, 130f);
        var gi = Ui.Icon(daily, "gift", 84f, avail ? Theme.Yellow : Theme.Dim);
        gi.rectTransform.At(0f, 0.5f, 24f, 0f, 84f, 84f);
        var dt1 = Ui.Txt(daily, "GÜNLÜK ÖDÜL", 32, Color.white, TextAlignmentOptions.MidlineLeft, true);
        dt1.rectTransform.At(0f, 1f, 130f, -22f, 290f, 40f);
        var dt2 = Ui.Txt(daily, avail ? "Hazır! Al" : "Yarın tekrar gel", 28, avail ? Theme.Green : Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
        dt2.rectTransform.At(0f, 1f, 130f, -70f, 290f, 36f);
        var db = daily.gameObject.AddComponent<UIButton>();
        db.onClick = ShowDaily;
        if (avail) Dot(daily, 1);
        tickers.Add(() =>
        {
            if (avail && gi != null) gi.rectTransform.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(Time.unscaledTime * 4f));
        });

        // servis (haritada gerçek araç varsa o gösterilir; yoksa 2B resim)
        if (!use3D)
        {
            var bus = BusView.Create(p, 900f, GameData.SelectedColor, d.finish);
            bus.spin = 520f;
            var brt = bus.GetComponent<RectTransform>();
            brt.At(1f, 0f, -60f, 82f, 900f, 450f);
            UITween.Slide(brt, new Vector2(1200f, 82f), new Vector2(-60f, 82f), 0.9f, 0.1f);
        }

        if (Application.isMobilePlatform) AdaptHomeForMobile(p);

        if (avail && !dailyPrompted)
        {
            dailyPrompted = true;
            UITween.Wait(0.7f, () => { if (cur == MenuScreen.Home && (modal == null || !modal.IsOpen)) ShowDaily(); });
        }
    }

    /// <summary>
    /// Mobil ana sayfa: sol üstteki başlık bloğu (alttan ~450 birim) ile sol alttaki OYNA yığını (~620 birim) 1080 birimlik referans yükseklikte
    /// sığar; geniş ekranlarda (20:9 vb.) tuval yüksekliği 1080'in altına düşünce üst üste biniyordu. Burada gerçek tuval yüksekliği (güvenli alan
    /// düşülmüş) hesaplanır; köşeye çapalı tüm öğeler kendi köşelerine göre aynı oranda (en az 0,7) ölçeklenir ve güvenli alan payı kadar içeri alınır.
    /// Masaüstünde (isMobilePlatform=false) çağrılmaz: düzen aynı kalır. Mobilde yalnızca yatay yön destekleniyor (GameData.MobileBoot).
    /// </summary>
    void AdaptHomeForMobile(RectTransform p)
    {
        float sc = Mathf.Sqrt((Screen.width / 1920f) * (Screen.height / 1080f));   // CanvasScaler: 1920x1080, match 0.5
        if (sc <= 0.001f) return;
        float H = Screen.height / sc;
        Rect sa = Screen.safeArea;
        float L = sa.xMin / sc, R = (Screen.width - sa.xMax) / sc, T = (Screen.height - sa.yMax) / sc, B = sa.yMin / sc;
        float k = Mathf.Clamp((H - T - B) / 1120f, 0.7f, 1f);
        foreach (Transform c in p)
        {
            var rt = c as RectTransform;
            if (rt == null || rt.GetComponent<BusView>() != null) continue;        // tween'li araç görseli olduğu gibi kalır
            if (rt.anchorMin != rt.anchorMax) continue;                            // tam ekran / uzayan öğeler
            float ax = rt.anchorMin.x, ay = rt.anchorMin.y;
            if ((ax != 0f && ax != 1f) || (ay != 0f && ay != 1f)) continue;        // yalnızca köşe çapalılar
            Vector2 pos = rt.anchoredPosition;
            pos.x = pos.x * k + (ax == 0f ? L : -R);
            pos.y = pos.y * k + (ay == 0f ? B : -T);
            rt.anchoredPosition = pos;
            rt.localScale = rt.localScale * k;
        }
    }

    void QuickStart()
    {
        GameData.Save();
        SceneLoader.StartGame();
    }

    // ------------------------------------------------------------------ günlük ödül penceresi
    void ShowDaily()
    {
        if (modal != null && modal.IsOpen) return;
        modal = UIModal.Open(root, "GÜNLÜK ÖDÜL", 1560f, 760f);
        var m = modal;
        bool avail = GameData.DailyAvailable;
        int claimed = GameData.DailyClaimedCount();

        var info = Ui.Txt(m.content, avail ? "Her gün giriş yap, ödüller büyüsün! 7. gün büyük ödül." : "Bugünkü ödülünü aldın. Yarın tekrar gel!", 34, Theme.Dim, TextAlignmentOptions.Center, true);
        info.rectTransform.At(0.5f, 1f, 0f, 0f, 1400f, 50f);

        var row = Ui.HBox(m.content, "Days", 16f);
        row.At(0.5f, 0.5f, 0f, 10f, 1480f, 330f);
        for (int i = 0; i < 7; i++)
        {
            bool done = i < claimed;
            bool today = avail && i == claimed;
            var c = Ui.Card(row, "Day" + i, today ? Theme.Card2 : Theme.Card, 26, true, true);
            c.sizeDelta = new Vector2(192f, 320f);
            var le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 192f;
            le.preferredHeight = 320f;
            var dl = Ui.Txt(c, (i + 1) + ". GÜN", 30, today ? Theme.Yellow : Theme.Dim, TextAlignmentOptions.Center, true);
            dl.rectTransform.At(0.5f, 1f, 0f, -18f, 180f, 40f);
            var coin = Ui.Icon(c, i == 6 ? "gift" : "coin", i == 6 ? 112f : 100f, i == 6 ? Theme.Yellow : Color.white);
            coin.rectTransform.At(0.5f, 0.5f, 0f, 14f, 112f, 112f);
            var amt = Ui.Txt(c, "+" + GameData.DailyRewards[i], 44, Color.white, TextAlignmentOptions.Center, true);
            amt.rectTransform.At(0.5f, 0f, 0f, 34f, 180f, 56f);
            if (done)
            {
                var shade = Ui.Panel(c, "Done", 26, new Color(0f, 0f, 0f, 0.55f));
                shade.rectTransform.Fill();
                var ck = Ui.Icon(c, "check", 90f, Theme.Green);
                ck.rectTransform.At(0.5f, 0.5f, 0f, 0f, 90f, 90f);
            }
            if (today)
            {
                var ol = Ui.Img(c, "Today", Sprites.Outline(26, 5), Theme.Yellow, true);
                ol.rectTransform.Fill();
                tickers.Add(() => { if (c != null) c.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(Time.unscaledTime * 5f)); });
            }
        }

        var btn = Ui.Button(m.content, avail ? "ÖDÜLÜ AL" : "YARIN GEL", avail ? BtnStyle.Green : BtnStyle.Dark, 520f, 110f, () =>
        {
            if (!GameData.DailyAvailable) { m.Close(); return; }
            int r = GameData.ClaimDaily();
            UIAudio.Coin();
            UIConfetti.Burst(root, 100);
            Toast("+" + r + " altın kazandın!", "coin");
            m.Close();
        }, avail ? "gift" : null, 44);
        btn.GetComponent<RectTransform>().At(0.5f, 0f, 0f, 0f, 520f, 110f);
        btn.SetInteractable(avail);
    }

    // ------------------------------------------------------------------ mod seçimi
    void BuildModes(RectTransform p)
    {
        Header(p, "MOD SEÇ");
        for (int m = 0; m < GameConfig.Modes; m++)
        {
            int mode = m;
            bool free = GameData.IsFree(m);
            Color accent = m == 0 ? Theme.Yellow : Theme.Teal;
            var card = Ui.Card(p, "Mode" + m, Theme.Card, 40);
            card.At(0.5f, 0.5f, (m - 0.5f) * 640f, -50f, 600f, 790f);
            var btn = card.gameObject.AddComponent<UIButton>();
            btn.onClick = () =>
            {
                GameData.Mode = mode;
                GameData.Save();
                if (GameData.IsFree(mode)) { ShowFreeSetup(); return; }
                selLevel = Mathf.Min(GameData.D.unlocked[mode], LevelTotal());
                SyncLevelPage();
                Go(MenuScreen.Levels);
            };
            UITween.Pop(card, 0.4f, 0.9f, 0.08f * m);

            var band = Ui.Panel(card, "Band", 40, new Color(accent.r, accent.g, accent.b, 0.18f));
            band.rectTransform.StretchX(1f, 0f, 300f);
            band.rectTransform.pivot = new Vector2(0.5f, 1f);
            band.rectTransform.anchoredPosition = Vector2.zero;
            if (free)
            {
                var ic = Ui.Icon(card, "pin", 150f, accent);
                ic.rectTransform.At(0.5f, 1f, 0f, -70f, 150f, 150f);
                var ic2 = Ui.Icon(card, "wheel", 90f, Color.white);
                ic2.rectTransform.At(0.5f, 1f, 120f, -190f, 90f, 90f);
            }
            else
            {
                var bus = BusView.Create(card, 480f, m == 0 ? GameData.Colors[0] : GameData.Colors[3], 1);
                bus.spin = 160f;
                bus.GetComponent<RectTransform>().At(0.5f, 1f, 0f, -30f, 480f, 240f);
            }

            var nm = Ui.Txt(card, GameData.ModeName(m), 46, Color.white, TextAlignmentOptions.Center, true);
            nm.rectTransform.At(0.5f, 1f, 0f, -315f, 550f, 66f);
            var tag = Ui.Panel(card, "Tag", 22, m == 0 ? Theme.Green : Theme.Teal);
            tag.rectTransform.At(0.5f, 1f, 0f, -392f, 220f, 44f);
            var tg = Ui.Txt(tag.rectTransform, m == 0 ? "100 GÖREV" : "ÖZGÜR", 26, Theme.Ink, TextAlignmentOptions.Center, true);
            tg.rectTransform.Fill();
            string ds = m == 0 ? "Okul, personel ve organizasyon seferleri. Durakları sırayla gez, yolcuları zamanında ulaştır; yol engellerine, yağmura ve geceye dikkat!"
                : "Süre yok, yakıt yok, kural yok. Şehirde dilediğin gibi gez; istersen yolcu görevleri al.";
            var desc = Ui.Txt(card, ds, 28, Theme.Dim, TextAlignmentOptions.Center, false, true);
            desc.rectTransform.At(0.5f, 1f, 0f, -450f, 500f, 130f);

            var prog = Ui.Bar(card, 480f, 20f, accent);
            prog.GetComponent<RectTransform>().At(0.5f, 0f, 0f, 150f, 480f, 20f);
            string ptxt;
            if (free)
            {
                prog.Value = Mathf.Clamp01(GameData.D.freeMeters / 3000f);
                ptxt = (GameData.D.freeMeters / 1000f).ToString("0.0") + " km gezildi";
            }
            else
            {
                prog.Value = (float)GameData.StarsInMode(m) / (GameConfig.Levels * 3);
                ptxt = "Görev " + Mathf.Min(GameData.D.unlocked[m], GameConfig.Levels) + "/" + GameConfig.Levels + "  •  " + GameData.StarsInMode(m) + "/" + (GameConfig.Levels * 3) + " yıldız";
            }
            var pt = Ui.Txt(card, ptxt, 28, Color.white, TextAlignmentOptions.Center, true);
            pt.rectTransform.At(0.5f, 0f, 0f, 180f, 540f, 40f);
            var go = Ui.Button(card, free ? "BAŞLA" : "SEÇ", BtnStyle.Green, 340f, 96f, () => btn.onClick(), free ? "play" : "next", 42);
            go.GetComponent<RectTransform>().At(0.5f, 0f, 0f, 36f, 340f, 96f);
        }
    }

    // ------------------------------------------------------------------ serbest mod ayarları
    void ShowFreeSetup()
    {
        if (modal != null && modal.IsOpen) return;
        modal = UIModal.Open(root, "SERBEST MOD", 1160f, 860f);
        freeModal = modal;
        var m = modal;
        var c = m.content;
        var d = GameData.D;

        var info = Ui.Txt(c, "Şehri kendi hızında keşfet. Süre, yakıt ve can sınırı yok.", 34, Theme.Dim, TextAlignmentOptions.Center, true, true);
        info.rectTransform.At(0.5f, 1f, 0f, 0f, 1000f, 90f);

        var lt = Ui.Txt(c, "GÜN SAATİ", 30, Theme.Teal, TextAlignmentOptions.MidlineLeft, true);
        lt.rectTransform.At(0.5f, 1f, 0f, -110f, 940f, 40f);
        var row = Ui.HBox(c, "Times", 18f);
        row.At(0.5f, 1f, 0f, -160f, 940f, 100f);
        string[] names = { "GÜNDÜZ", "AKŞAM", "GECE" };
        string[] icons = { "speed", "clock", "star" };
        var btns = new UIButton[3];
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            btns[i] = Ui.Button(row, names[i], d.freeTime == i ? BtnStyle.Yellow : BtnStyle.Dark, 300f, 96f, () =>
            {
                GameData.D.freeTime = idx;
                GameData.Save();
                if (use3D) MapRuntime.I.SetTimeOfDay(idx);
                for (int j = 0; j < btns.Length; j++) btns[j].SetStyle(j == idx ? BtnStyle.Yellow : BtnStyle.Dark);
            }, icons[i], 34);
        }

        var card = Ui.Card(c, "Stops", Theme.Card, 28);
        card.At(0.5f, 1f, 0f, -300f, 940f, 150f);
        var ic = Ui.Icon(card, "people", 64f, Theme.Yellow);
        ic.rectTransform.At(0f, 0.5f, 34f, 0f, 64f, 64f);
        var tt = Ui.Txt(card, "Yolcu görevleri", 38, Color.white, TextAlignmentOptions.MidlineLeft, true);
        tt.rectTransform.At(0f, 1f, 120f, -24f, 520f, 50f);
        var ts = Ui.Txt(card, "Haritada durak çıkar; yolcu al, bırak, puan kazan.", 24, Theme.Dim, TextAlignmentOptions.MidlineLeft, true, true);
        ts.rectTransform.At(0f, 1f, 120f, -76f, 600f, 56f);
        var sw = Ui.Switch(card, d.freeStops, v => { GameData.D.freeStops = v; GameData.Save(); });
        sw.GetComponent<RectTransform>().At(1f, 0.5f, -40f, 0f, 140f, 76f);

        var tip = Ui.Txt(c, GameData.TouchScheme ? "Kontrol türünü Ayarlar > Kontroller bölümünden değiştirebilirsin." : "R: yola koy   •   C: kamera   •   M: harita   •   Esc: duraklat", 26, Theme.Dim, TextAlignmentOptions.Center, true, true);
        tip.rectTransform.At(0.5f, 1f, 0f, -480f, 960f, 70f);

        var go = Ui.Button(c, "SÜRÜŞE BAŞLA", BtnStyle.Green, 560f, 120f, () =>
        {
            GameData.Mode = GameConfig.FreeMode;
            GameData.Save();
            SceneLoader.StartGame();
        }, "play", 50);
        go.GetComponent<RectTransform>().At(0.5f, 0f, 0f, 0f, 560f, 120f);
    }

    // ------------------------------------------------------------------ görev haritası (sayfalı)
    const int PerPage = 10;
    int levelPage;

    static int LevelTotal() { return Mathf.Clamp(Missions.Available ? Missions.Count : GameConfig.Levels, 1, GameConfig.Levels); }

    void BuildLevels(RectTransform p)
    {
        if (GameData.IsFree(GameData.Mode)) GameData.Mode = 0;
        Header(p, GameData.ModeName(GameData.Mode));
        int total = LevelTotal();
        selLevel = Mathf.Clamp(selLevel, 1, Mathf.Max(1, Mathf.Min(GameData.D.unlocked[GameData.Mode], total)));
        int pages = Mathf.CeilToInt(total / (float)PerPage);
        levelPage = Mathf.Clamp(levelPage, 0, pages - 1);
        int first = levelPage * PerPage;
        int cnt = Mathf.Min(PerPage, total - first);

        var map = Ui.NewRt("Map", p);
        map.At(0f, 0.5f, 50f, -20f, 1240f, 640f);
        float[] ys = { -110f, 70f, -70f, 110f, -20f };
        var pos = new Vector2[cnt];
        float stepX = 1010f / Mathf.Max(1, PerPage - 1);
        for (int i = 0; i < cnt; i++) pos[i] = new Vector2(100f + i * stepX, ys[i % ys.Length]);

        for (int i = 0; i < cnt - 1; i++)
        {
            Vector2 a = pos[i], b = pos[i + 1];
            Vector2 mid = (a + b) * 0.5f;
            float len = Vector2.Distance(a, b);
            float ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            bool open = GameData.IsUnlocked(GameData.Mode, first + i + 2);
            var seg = Ui.Img(map, "Path" + i, Sprites.Round(8), open ? new Color(1f, 0.78f, 0.1f, 0.95f) : new Color(1f, 1f, 1f, 0.2f), true);
            seg.rectTransform.At(0f, 0.5f, mid.x, mid.y, len, 16f);
            seg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, ang);
        }

        levelDetail = Ui.Card(p, "Detail", Theme.Bg1, 38);
        levelDetail.At(1f, 0.5f, -40f, -50f, 540f, 800f);
        Image selGlow = Ui.Glow(map, new Color(1f, 0.8f, 0.2f, 0.6f), 330f);
        bool selInPage = selLevel > first && selLevel <= first + cnt;
        Vector2 gp = selInPage ? pos[selLevel - 1 - first] : Vector2.zero;
        selGlow.rectTransform.At(0f, 0.5f, gp.x, gp.y, 330f, 330f);
        selGlow.gameObject.SetActive(selInPage);

        for (int i = 0; i < cnt; i++)
        {
            int lv = first + i + 1;
            int li = i;
            bool unlocked = GameData.IsUnlocked(GameData.Mode, lv);
            int stars = GameData.BestStars(GameData.Mode, lv);
            BtnStyle st = !unlocked ? BtnStyle.Dark : (stars > 0 ? BtnStyle.Green : BtnStyle.Yellow);
            UIButton node = null;
            node = Ui.Button(map, unlocked ? lv.ToString() : "", st, 150f, 150f, () =>
            {
                if (!GameData.IsUnlocked(GameData.Mode, lv))
                {
                    Toast("Önce önceki görevi bitir!", "lock", true);
                    UITween.Shake(node.GetComponent<RectTransform>(), 10f, 0.3f);
                    return;
                }
                selLevel = lv;
                selGlow.gameObject.SetActive(true);
                selGlow.rectTransform.anchoredPosition = pos[li];
                FillLevelDetail();
            }, unlocked ? null : "lock", lv >= 100 ? 56 : 76);
            node.GetComponent<RectTransform>().At(0f, 0.5f, pos[i].x, pos[i].y, 150f, 150f);
            for (int s2 = 0; s2 < 3; s2++)
            {
                // düğme sol-orta (pivot 0,0.5) çapalı: merkezi pos.x + 75. Yıldızlar da merkez pivotla o merkeze göre dizilir.
                var sImg = Ui.Icon(map, s2 < stars ? "star" : "star_off", 44f, Color.white);
                sImg.rectTransform.At(0f, 0.5f, pos[i].x + 75f + (s2 - 1) * 48f, pos[i].y - 108f + (s2 == 1 ? -8f : 0f), 44f, 44f);
                sImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }
        }

        // sayfa düğmeleri
        var prev = Ui.Button(p, "<", levelPage > 0 ? BtnStyle.Blue : BtnStyle.Dark, 120f, 84f, () =>
        {
            if (levelPage <= 0) return;
            levelPage--;
            Go(MenuScreen.Levels, false);
        }, null, 44);
        prev.GetComponent<RectTransform>().At(0f, 0f, 60f, 60f, 120f, 84f);
        var next = Ui.Button(p, ">", levelPage < pages - 1 ? BtnStyle.Blue : BtnStyle.Dark, 120f, 84f, () =>
        {
            if (levelPage >= pages - 1) return;
            levelPage++;
            Go(MenuScreen.Levels, false);
        }, null, 44);
        next.GetComponent<RectTransform>().At(0f, 0f, 810f, 60f, 120f, 84f);
        var pl = Ui.Txt(p, "Görev " + (first + 1) + " - " + (first + cnt) + "   (" + (levelPage + 1) + "/" + pages + ")", 34, Color.white, TextAlignmentOptions.Center, true);
        pl.rectTransform.At(0f, 0f, 190f, 66f, 610f, 70f);
        var cur2 = Ui.Button(p, "SON GÖREV", BtnStyle.Green, 290f, 84f, () =>
        {
            int target = Mathf.Min(GameData.D.unlocked[GameData.Mode], total);
            selLevel = Mathf.Max(1, target);
            levelPage = (selLevel - 1) / PerPage;
            Go(MenuScreen.Levels, false);
        }, null, 28);
        cur2.GetComponent<RectTransform>().At(0f, 0f, 960f, 60f, 290f, 84f);

        tickers.Add(() =>
        {
            if (selGlow != null) selGlow.color = new Color(1f, 0.8f, 0.2f, 0.45f + 0.2f * Mathf.Sin(Time.unscaledTime * 4f));
        });
        FillLevelDetail();
    }

    /// <summary>Menü açılırken seçili görevin sayfasını bulur.</summary>
    void SyncLevelPage() { levelPage = Mathf.Max(0, (selLevel - 1) / PerPage); }

    void FillLevelDetail()
    {
        if (levelDetail == null) return;
        for (int i = levelDetail.childCount - 1; i >= 0; i--)
        {
            string n = levelDetail.GetChild(i).name;
            if (n == "Shadow" || n == "Body" || n == "Outline") continue;
            Destroy(levelDetail.GetChild(i).gameObject);
        }
        int mode = GameData.Mode;
        var def = GameData.GetLevel(mode, selLevel);
        var c = levelDetail;
        var ld = Missions.Get(selLevel);

        var lab = Ui.Txt(c, "GÖREV " + selLevel, 28, Theme.Dim, TextAlignmentOptions.Center, true);
        lab.rectTransform.At(0.5f, 1f, 0f, -26f, 480f, 36f);
        var nm = Ui.Txt(c, ld != null ? Missions.KindText(selLevel) : def.name, 38, Color.white, TextAlignmentOptions.Center, true);
        nm.rectTransform.At(0.5f, 1f, 0f, -66f, 510f, 60f);

        int best = GameData.BestStars(mode, selLevel);
        for (int s = 0; s < 3; s++)
        {
            var im = Ui.Icon(c, s < best ? "star" : "star_off", 84f, Color.white);
            im.rectTransform.At(0.5f, 1f, (s - 1) * 96f, -150f, 84f, 84f);
        }

        float y = -262f;
        DetailRow(c, y, "clock", "Süre", Ui.Clock(def.time)); y -= 64f;
        DetailRow(c, y, "people", "Yolcu", def.passengers.ToString()); y -= 64f;
        DetailRow(c, y, "pin", "Durak", ld != null ? ld.stops.Count.ToString() : "-"); y -= 64f;
        DetailRow(c, y, "info", "Koşul", Missions.ConditionText(selLevel), 28, 330f); y -= 64f;
        DetailRow(c, y, "trophy", "En iyi puan", Ui.Num(GameData.BestScore(mode, selLevel))); y -= 64f;
        DetailRow(c, y, "speed", "Zorluk", "");
        var diff = Ui.Bar(c, 200f, 18f, Color.Lerp(Theme.Green, Theme.Red, (def.difficulty - 1) / 4f));
        diff.GetComponent<RectTransform>().At(1f, 1f, -34f, y - 24f, 200f, 18f);
        diff.Value = def.difficulty / 5f;

        var go = Ui.Button(c, "BAŞLA", BtnStyle.Yellow, 440f, 118f, () =>
        {
            GameData.Mode = mode;
            GameData.CurrentLevel = selLevel;
            GameData.Save();
            SceneLoader.StartGame();
        }, "play", 56);
        go.GetComponent<RectTransform>().At(0.5f, 0f, 0f, 40f, 440f, 118f);
    }

    void DetailRow(RectTransform c, float y, string icon, string label, string value, int fs = 38, float vw = 220f)
    {
        var ic = Ui.Icon(c, icon, 44f, Theme.Teal);
        ic.rectTransform.At(0f, 1f, 34f, y, 44f, 44f);
        var l = Ui.Txt(c, label, 32, Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
        l.rectTransform.At(0f, 1f, 92f, y + 2f, 240f, 44f);
        var v = Ui.Txt(c, value, fs, Color.white, TextAlignmentOptions.MidlineRight, true);
        v.rectTransform.At(1f, 1f, -34f, y + 2f, vw, 44f);
    }
}
