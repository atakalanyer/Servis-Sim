using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Garaj, istatistik (grafikler), görevler, başarımlar, rekorlar.</summary>
public partial class MenuUI
{
    // ================================================================== GARAJ (MenuUI.Garage.cs)
    void FillVehicleCards()
    {
        if (garageVeh == null) return;
        for (int i = garageVeh.childCount - 1; i >= 0; i--) Destroy(garageVeh.GetChild(i).gameObject);
        int sel = Vehicles.Selected;
        for (int i = 0; i < Vehicles.Count; i++)
        {
            int id = i;
            var v = Vehicles.Get(i);
            bool open = Vehicles.Unlocked(i);
            bool model = Vehicles.HasModel(i);
            bool selected = sel == i;
            var cell = Ui.Card(garageVeh, "Veh" + i, selected ? Theme.Card2 : Theme.Card, 24, false, true);
            cell.At(0f, 1f, i * 200f, 0f, 190f, 84f);
            var nm = Ui.Txt(cell, v.name, 26, open ? Color.white : Theme.Dim, TextAlignmentOptions.Center, true);
            nm.rectTransform.At(0.5f, 1f, 0f, -8f, 176f, 34f);
            nm.enableAutoSizing = true; nm.fontSizeMin = 14; nm.fontSizeMax = 26;
            string st; Color sc;
            if (!open) { st = v.unlockWins + " görev (" + Mathf.Min(GameData.WonCount(), v.unlockWins) + "/" + v.unlockWins + ")"; sc = Theme.Red; }
            else if (!model) { st = "MODEL YOK"; sc = Theme.Orange; }
            else if (selected) { st = "SEÇİLİ"; sc = Theme.Yellow; }
            else { st = "AÇIK"; sc = Theme.Green; }
            var tx = Ui.Txt(cell, st, 20, sc, TextAlignmentOptions.Center, true);
            tx.rectTransform.At(0.5f, 0f, 0f, 10f, 176f, 30f);
            tx.enableAutoSizing = true; tx.fontSizeMin = 12; tx.fontSizeMax = 20;
            if (selected)
            {
                var ol = Ui.Img(cell, "Sel", Sprites.Outline(24, 5), Theme.Yellow, true);
                ol.rectTransform.Fill();
            }
            if (!open)
            {
                var lk = Ui.Icon(cell, "lock", 34f, Color.white);
                lk.rectTransform.At(1f, 1f, -8f, -8f, 26f, 26f);
            }
            var b = cell.gameObject.AddComponent<UIButton>();
            b.onClick = () =>
            {
                if (!Vehicles.Unlocked(id)) { UIAudio.Error(); Toast(Vehicles.Get(id).name + ": " + Vehicles.UnlockText(id), "lock", true); return; }
                if (!Vehicles.HasModel(id)) { UIAudio.Error(); Toast("Model dosyası içe aktarılmamış (README'ye bak).", "warning", true); return; }
                if (Vehicles.Selected == id) return;
                Vehicles.Selected = id;
                if (use3D) MapRuntime.I.SetVehicle(id);
                UIAudio.Click();
                RefreshGarage();
            };
        }
    }

    // ================================================================== İSTATİSTİK
    RectTransform ChartCard(Transform parent, string title, float w, float h)
    {
        var c = Ui.Card(parent, "ChartCard", Theme.Card, 30);
        c.sizeDelta = new Vector2(w, h);
        var le = c.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = h;
        var t = Ui.Txt(c, title, 32, Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
        t.rectTransform.At(0f, 1f, 32f, -16f, w - 64f, 44f);
        return c;
    }

    void StatTile(Transform parent, string icon, string label, string value, Color iconColor)
    {
        var c = Ui.Card(parent, "Tile", Theme.Card, 28);
        var ic = Ui.Icon(c, icon, 64f, iconColor);
        ic.rectTransform.At(0f, 0.5f, 26f, 0f, 64f, 64f);
        var v = Ui.Txt(c, value, 50, Color.white, TextAlignmentOptions.MidlineLeft, true);
        v.rectTransform.At(0f, 1f, 110f, -20f, 300f, 64f);
        var l = Ui.Txt(c, label, 26, Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
        l.rectTransform.At(0f, 0f, 110f, 22f, 300f, 36f);
    }

    void BuildStats(RectTransform p)
    {
        Header(p, "İSTATİSTİKLER");
        var d = GameData.D;
        var sr = Ui.Scroll(p, "Scroll", true, 26f, 0);
        sr.GetComponent<RectTransform>().Fill(70f, 70f, 140f, 20f);
        var content = sr.content;

        var tiles = Ui.Grid(content, "Tiles", 430f, 150f, 20f, 20f, 4);
        string winPct = d.games > 0 ? Mathf.RoundToInt(100f * d.wins / d.games) + "%" : "-";
        StatTile(tiles, "flag", "Oynanan oyun", Ui.Num(d.games), Theme.Blue);
        StatTile(tiles, "trophy", "Kazanma oranı", winPct, Theme.Yellow);
        StatTile(tiles, "people", "Taşınan yolcu", Ui.Num(d.passengers), Theme.Teal);
        StatTile(tiles, "star_w", "Toplam puan", Ui.Num(d.score), Theme.Orange);
        StatTile(tiles, "pin", "Yapılan yol", (d.meters / 1000f).ToString("0.0") + " km", Theme.Green);
        StatTile(tiles, "clock", "Oynama süresi", Ui.Duration(d.seconds), Theme.Blue);
        StatTile(tiles, "bolt", "En yüksek kombo", "x" + d.maxCombo, Theme.Orange);
        StatTile(tiles, "coin", "Toplam kazanılan altın", Ui.Num(d.totalCoins), Color.white);

        // son oyunlar
        var rowA = Ui.HBox(content, "RowA", 20f, TextAnchor.UpperLeft);
        rowA.sizeDelta = new Vector2(1780f, 480f);
        var le1 = rowA.gameObject.AddComponent<LayoutElement>();
        le1.preferredWidth = 1780f;
        le1.preferredHeight = 480f;
        int n = d.history.Count;
        var vals = new float[n];
        var cum = new float[n];
        var labs = new string[n];
        float run = 0f;
        for (int i = 0; i < n; i++) { vals[i] = d.history[i]; run += vals[i]; cum[i] = run; labs[i] = (i + 1).ToString(); }
        var c1 = ChartCard(rowA, "SON OYUNLARIN PUANI", 880f, 480f);
        var c2 = ChartCard(rowA, "BİRİKEN PUAN", 880f, 480f);
        if (n > 0)
        {
            UICharts.Bars(c1, "Bars", 820f, 400f, labs, vals, Theme.Yellow).At(0.5f, 0f, 0f, 14f, 820f, 400f);
            UICharts.Line(c2, "Line", 820f, 400f, labs, cum, Theme.Teal).At(0.5f, 0f, 0f, 14f, 820f, 400f);
        }
        else
        {
            EmptyNote(c1);
            EmptyNote(c2);
        }

        // bölüm yıldızları + kazanma oranı
        var rowB = Ui.HBox(content, "RowB", 20f, TextAnchor.UpperLeft);
        rowB.sizeDelta = new Vector2(1780f, 480f);
        var le2 = rowB.gameObject.AddComponent<LayoutElement>();
        le2.preferredWidth = 1780f;
        le2.preferredHeight = 480f;
        var c3 = ChartCard(rowB, "GÖREV YILDIZLARI (10'ar görevlik gruplar, en çok 30 yıldız)", 1130f, 480f);
        int groups = Mathf.CeilToInt(GameConfig.Levels / 10f);
        var sv = new float[groups];
        var sl = new string[groups];
        var scol = new Color[groups];
        for (int g = 0; g < groups; g++)
        {
            float sum = 0f;
            for (int l = g * 10; l < Mathf.Min(GameConfig.Levels, g * 10 + 10); l++) sum += GameData.BestStars(0, l + 1);
            sv[g] = sum;
            sl[g] = (g * 10 + 1) + "-" + Mathf.Min(GameConfig.Levels, g * 10 + 10);
            scol[g] = g % 2 == 0 ? Theme.Yellow : Theme.Orange;
        }
        UICharts.Bars(c3, "Stars", 1070f, 400f, sl, sv, Theme.Yellow, scol).At(0.5f, 0f, 0f, 14f, 1070f, 400f);

        var c4 = ChartCard(rowB, "KAZANMA ORANI", 630f, 480f);
        int lost = Mathf.Max(0, d.games - d.wins);
        var donut = UICharts.Donut(c4, "Donut", 330f, new float[] { d.wins, lost }, new Color[] { Theme.Green, Theme.Red }, winPct, "kazanma");
        donut.At(0.5f, 0.5f, 0f, -10f, 330f, 330f);
        var lg1 = Ui.Txt(c4, "● Kazanılan: " + d.wins, 26, Theme.Green, TextAlignmentOptions.Left, true);
        lg1.rectTransform.At(0f, 0f, 36f, 18f, 280f, 36f);
        var lg2 = Ui.Txt(c4, "● Kaybedilen: " + lost, 26, Theme.Red, TextAlignmentOptions.Right, true);
        lg2.rectTransform.At(1f, 0f, -36f, 18f, 280f, 36f);

        Ui.Spacer(content, 10f, 20f);
        Ui.Rebuild(content);
    }

    void EmptyNote(RectTransform card)
    {
        var t = Ui.Txt(card, "Henüz oyun oynanmadı.\nİlk görevini bitirince grafik burada görünecek.", 30, Theme.Dim, TextAlignmentOptions.Center, true, true);
        t.rectTransform.At(0.5f, 0.5f, 0f, -20f, 700f, 120f);
    }

    // ================================================================== GÖREVLER
    void BuildMissions(RectTransform p)
    {
        Header(p, "GÖREVLER");
        GameData.EnsureMissions();
        var d = GameData.D;

        var sub = Ui.Txt(p, "Günlük görevler — tamamla, altınları topla", 34, Theme.Dim, TextAlignmentOptions.Center, true);
        sub.rectTransform.At(0.5f, 1f, 0f, -150f, 1200f, 50f);

        int done = 0;
        for (int i = 0; i < 3; i++) if (d.missionDone[i]) done++;

        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            var m = GameData.MissionPool[Mathf.Clamp(d.missionIdx[i], 0, GameData.MissionPool.Length - 1)];
            bool complete = GameData.MissionComplete(i);
            bool claimed = d.missionDone[i];
            var c = Ui.Card(p, "Mission" + i, claimed ? new Color(0.12f, 0.2f, 0.2f) : Theme.Card, 34);
            c.At(0.5f, 1f, 0f, -220f - i * 215f, 1400f, 200f);
            UITween.Pop(c, 0.35f, 0.92f, 0.1f * i);

            string icon = m.kind == "pass" ? "people" : m.kind == "score" ? "star_w" : m.kind == "win" ? "trophy" : m.kind == "meters" ? "pin" : "bolt";
            var ring = Ui.Img(c, "IconBg", Sprites.Circle(), claimed ? Theme.Green : (complete ? Theme.Yellow : Theme.Card2));
            ring.rectTransform.At(0f, 0.5f, 34f, 0f, 120f, 120f);
            var ic = Ui.Icon(c, claimed ? "check" : icon, 70f, (complete || claimed) ? Theme.Ink : Theme.Teal);
            ic.rectTransform.At(0f, 0.5f, 59f, 0f, 70f, 70f);

            var t = Ui.Txt(c, m.title, 44, Color.white, TextAlignmentOptions.MidlineLeft, true);
            t.rectTransform.At(0f, 1f, 190f, -22f, 700f, 56f);
            var ds = Ui.Txt(c, m.desc, 30, Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
            ds.rectTransform.At(0f, 1f, 190f, -78f, 700f, 40f);
            int prog = Mathf.Min(d.missionProg[i], m.target);
            var bar = Ui.Bar(c, 640f, 26f, complete ? Theme.Green : Theme.Teal);
            bar.GetComponent<RectTransform>().At(0f, 0f, 190f, 28f, 640f, 26f);
            bar.Value = (float)prog / m.target;
            var pt = Ui.Txt(c, Ui.Num(prog) + " / " + Ui.Num(m.target), 28, Color.white, TextAlignmentOptions.MidlineLeft, true);
            pt.rectTransform.At(0f, 0f, 850f, 22f, 200f, 40f);

            TMP_Text rt;
            var chip = Ui.Pill(c, "coin", "+" + m.reward, Color.white, out rt, 200f, 62f);
            chip.At(1f, 1f, -34f, -26f, 200f, 62f);
            var btn = Ui.Button(c, claimed ? "ALINDI" : "AL", claimed ? BtnStyle.Dark : BtnStyle.Green, 220f, 84f, () =>
            {
                int r = GameData.ClaimMission(idx);
                if (r > 0)
                {
                    UIAudio.Coin();
                    Toast("+" + r + " altın kazandın!", "coin");
                    Go(MenuScreen.Missions, false);
                }
            }, null, 36);
            btn.GetComponent<RectTransform>().At(1f, 0f, -34f, 24f, 220f, 84f);
            btn.SetInteractable(complete && !claimed);
        }

        var foot = Ui.Txt(p, "", 32, Theme.Dim, TextAlignmentOptions.Center, true);
        foot.rectTransform.At(0.5f, 0f, 0f, 90f, 1200f, 44f);
        var cnt = Ui.Txt(p, done + "/3 görev alındı", 34, Color.white, TextAlignmentOptions.Center, true);
        cnt.rectTransform.At(0.5f, 0f, 0f, 150f, 1200f, 48f);
        tickers.Add(() =>
        {
            var tt = GameData.TimeToReset();
            if (foot != null) foot.text = "Yeni görevlere kalan süre: " + ((int)tt.TotalHours).ToString("00") + ":" + tt.Minutes.ToString("00") + ":" + tt.Seconds.ToString("00");
        });
    }

    // ================================================================== BAŞARIMLAR
    void BuildAchievements(RectTransform p)
    {
        Header(p, "BAŞARIMLAR");
        var d = GameData.D;
        int total = GameData.Achievements.Length;
        int have = d.ach.Count;

        var bar = Ui.Bar(p, 700f, 24f, Theme.Yellow);
        bar.GetComponent<RectTransform>().At(0.5f, 1f, 0f, -170f, 700f, 24f);
        bar.Value = (float)have / total;
        var cnt = Ui.Txt(p, have + " / " + total + " açıldı", 32, Color.white, TextAlignmentOptions.Center, true);
        cnt.rectTransform.At(0.5f, 1f, 0f, -134f, 700f, 40f);

        var sr = Ui.Scroll(p, "Scroll", true, 20f, 0);
        sr.GetComponent<RectTransform>().Fill(70f, 70f, 220f, 20f);
        var grid = Ui.Grid(sr.content, "Grid", 880f, 170f, 20f, 20f, 2);

        for (int i = 0; i < total; i++)
        {
            var a = GameData.Achievements[i];
            bool got = GameData.HasAchievement(a.id);
            float val = Mathf.Min(a.value(d), a.target);
            var c = Ui.Card(grid, "Ach" + i, got ? new Color(0.17f, 0.24f, 0.2f) : Theme.Card, 28);
            var circ = Ui.Img(c, "IconBg", Sprites.Circle(), got ? Theme.Yellow : new Color(1f, 1f, 1f, 0.1f));
            circ.rectTransform.At(0f, 0.5f, 28f, 0f, 110f, 110f);
            var ic = Ui.Icon(c, a.icon, 62f, got ? Theme.Ink : new Color(1f, 1f, 1f, 0.35f));
            ic.rectTransform.At(0f, 0.5f, 52f, 0f, 62f, 62f);
            var t = Ui.Txt(c, a.title, 38, got ? Color.white : new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.MidlineLeft, true);
            t.rectTransform.At(0f, 1f, 160f, -16f, 480f, 48f);
            var ds = Ui.Txt(c, a.desc, 26, Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
            ds.rectTransform.At(0f, 1f, 160f, -62f, 520f, 36f);
            var pb = Ui.Bar(c, 420f, 20f, got ? Theme.Green : Theme.Teal);
            pb.GetComponent<RectTransform>().At(0f, 0f, 160f, 24f, 420f, 20f);
            pb.Value = a.target <= 0f ? 1f : val / a.target;
            string vs = a.target >= 100f ? Ui.Num(Mathf.RoundToInt(val)) + "/" + Ui.Num(Mathf.RoundToInt(a.target)) : Mathf.FloorToInt(val) + "/" + Mathf.RoundToInt(a.target);
            var pt = Ui.Txt(c, vs, 24, Color.white, TextAlignmentOptions.MidlineLeft, true);
            pt.rectTransform.At(0f, 0f, 596f, 18f, 150f, 32f);
            TMP_Text rt;
            var chip = Ui.Pill(c, "coin", "+" + a.reward, Color.white, out rt, 150f, 54f);
            chip.At(1f, 1f, -22f, -20f, 150f, 54f);
            if (got)
            {
                var ck = Ui.Icon(c, "check", 54f, Theme.Green);
                ck.rectTransform.At(1f, 0f, -42f, 22f, 54f, 54f);
            }
        }
        Ui.Spacer(sr.content, 10f, 20f);
        Ui.Rebuild(sr.content);
    }

    // ================================================================== REKORLAR
    static string Rank(int stars)
    {
        if (stars < 5) return "Çaylak Şoför";
        if (stars < 12) return "Deneyimli Şoför";
        if (stars < 22) return "Hat Ustası";
        return "Dolmuş Efsanesi";
    }

    void BuildRecords(RectTransform p)
    {
        Header(p, "REKORLAR");
        int stars = GameData.TotalStars();

        var top = Ui.Card(p, "Rank", Theme.Card2, 34);
        top.At(0.5f, 1f, 0f, -140f, 1800f, 150f);
        var ic = Ui.Icon(top, "medal", 96f, Theme.Yellow);
        ic.rectTransform.At(0f, 0.5f, 40f, 0f, 96f, 96f);
        var rk = Ui.Txt(top, Rank(stars), 56, Theme.Yellow, TextAlignmentOptions.MidlineLeft, true);
        rk.rectTransform.At(0f, 1f, 170f, -18f, 800f, 70f);
        var rs = Ui.Txt(top, "Rütben • " + stars + " yıldız toplandı", 30, Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
        rs.rectTransform.At(0f, 0f, 170f, 22f, 1000f, 40f);
        int bestSum = 0;
        for (int m = 0; m < GameConfig.LevelModes; m++) for (int l = 1; l <= GameConfig.Levels; l++) bestSum += GameData.BestScore(m, l);
        var bs = Ui.Txt(top, Ui.Num(bestSum), 64, Color.white, TextAlignmentOptions.MidlineRight, true);
        bs.rectTransform.At(1f, 1f, -40f, -14f, 500f, 80f);
        var bl = Ui.Txt(top, "REKOR PUAN TOPLAMI", 26, Theme.Dim, TextAlignmentOptions.MidlineRight, true);
        bl.rectTransform.At(1f, 0f, -40f, 22f, 500f, 36f);

        int total = LevelTotal();
        int played = 0;
        for (int l = 1; l <= total; l++) if (GameData.BestStars(0, l) > 0 || GameData.BestScore(0, l) > 0) played++;
        rs.text = "Rütben • " + stars + " yıldız • " + played + " / " + total + " görev tamamlandı";

        // bölüm listesi: yalnızca gerçek görev sayısı kadar satır, kaydırılabilir
        var card = Ui.Card(p, "Table", Theme.Card, 34);
        card.anchorMin = new Vector2(0.5f, 0f);
        card.anchorMax = new Vector2(0.5f, 1f);
        card.pivot = new Vector2(0.5f, 1f);
        card.offsetMin = new Vector2(-900f, 30f);
        card.offsetMax = new Vector2(900f, -318f);
        var h1 = Ui.Txt(card, "GÖREV", 24, Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
        h1.rectTransform.At(0f, 1f, 60f, -18f, 400f, 34f);
        var h2 = Ui.Txt(card, "YILDIZ", 24, Theme.Dim, TextAlignmentOptions.Center, true);
        h2.rectTransform.At(0.5f, 1f, 120f, -18f, 300f, 34f);
        var h3 = Ui.Txt(card, "EN İYİ PUAN", 24, Theme.Dim, TextAlignmentOptions.MidlineRight, true);
        h3.rectTransform.At(1f, 1f, -100f, -18f, 300f, 34f);

        var sr = Ui.Scroll(card, "Scroll", true, 10f, 0);
        sr.GetComponent<RectTransform>().Fill(24f, 24f, 64f, 20f);
        for (int l = 1; l <= total; l++)
        {
            int bs2 = GameData.BestStars(0, l);
            int sc = GameData.BestScore(0, l);
            bool open = GameData.IsUnlocked(0, l);
            var row = Ui.Panel(sr.content, "Row" + l, 20, new Color(1f, 1f, 1f, l % 2 == 0 ? 0.03f : 0.08f));
            row.rectTransform.sizeDelta = new Vector2(1710f, 80f);
            var num = Ui.Txt(row.rectTransform, l.ToString(), 32, open ? Theme.Yellow : Theme.Dim, TextAlignmentOptions.Center, true);
            num.rectTransform.At(0f, 0.5f, 20f, 0f, 70f, 50f);
            string nmText = GameData.GetLevel(0, l).name;
            if (string.IsNullOrEmpty(nmText)) nmText = "Görev " + l;
            var nm = Ui.Txt(row.rectTransform, nmText, 32, open ? Color.white : Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
            nm.overflowMode = TextOverflowModes.Ellipsis;
            nm.rectTransform.At(0f, 0.5f, 100f, 0f, 700f, 50f);
            for (int st = 0; st < 3; st++)
            {
                var sImg = Ui.Icon(row.rectTransform, st < bs2 ? "star" : "star_off", 46f, Color.white);
                sImg.rectTransform.At(0.5f, 0.5f, 120f + (st - 1) * 56f, 0f, 46f, 46f);
            }
            var pt = Ui.Txt(row.rectTransform, sc > 0 ? Ui.Num(sc) : "—", 36, sc > 0 ? Theme.Yellow : Theme.Dim, TextAlignmentOptions.MidlineRight, true);
            pt.rectTransform.At(1f, 0.5f, -50f, 0f, 260f, 50f);
            if (!open)
            {
                var lk = Ui.Icon(row.rectTransform, "lock", 36f, Theme.Dim);
                lk.rectTransform.At(1f, 0.5f, -340f, 0f, 36f, 36f);
            }
        }
        Ui.Spacer(sr.content, 10f, 10f);
        Ui.Rebuild(sr.content);
    }
}
