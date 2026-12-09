// 这个文件管新观战画面的右栏「智能体的一天」：看、想、选、得分四步。
// 它不算数：看到的数是模型那一天的观测原样。
// 档位、仓位、得分、累计得分都取自观战底座。
// 得分说明由底座给的训练设置拼成。
// 一条决定：「看」里显示模型看到的原数，多数压在 −1～1。
// 不在画面里换算回百分比，因为画面层不许自己再算一遍。
// 2026-12-03 执行时定，派活会话当天裁决维持（W28 67C 裁决账和独立验收）。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是右栏：开场按这一档观测建好格子，每天按底座的数重写。</summary>
    public sealed class ArenaLoopPanel
    {
        const float Left = ArenaLayout.LoopLeft, Width = ArenaLayout.LoopWidth, Row = ArenaLayout.LoopRow;

        readonly ArenaUi ui;
        readonly VisualElement panel;
        readonly Dictionary<string, Label> values = new Dictionary<string, Label>();
        readonly List<VisualElement> spark = new List<VisualElement>();
        readonly List<VisualElement> dial = new List<VisualElement>();
        readonly List<Label> dialLabels = new List<Label>();
        readonly List<VisualElement> rewardBars = new List<VisualElement>();
        Label count, total, actual, rewardToday, rewardTotal, formulaZh, formulaEn, footer, footerEn;
        VisualElement band, marker;
        IReadOnlyList<ObservationGroup> groups;

        /// <summary>这个构造函数建右栏的外框，里面的格子等 <see cref="ShowSession"/> 再建。</summary>
        public ArenaLoopPanel(VisualElement root, ArenaUi ui)
        {
            this.ui = ui;
            Rect r = ArenaLayout.RightColumn;
            panel = ui.Box(root, r.x, r.y, r.width, r.height, ArenaPalette.PanelWarm, "loop-panel");
        }

        /// <summary>这个函数按这一场的观测档重建右栏的格子。</summary>
        public void ShowSession(ArenaSession session)
        {
            panel.Clear();
            values.Clear();
            spark.Clear();
            dial.Clear();
            dialLabels.Clear();
            rewardBars.Clear();
            groups = ObservationGroups.For(session.ObservationSet);
            ui.Box(panel, 0, 0, 2, ArenaLayout.RightColumn.height, ArenaPalette.Ink);
            ArenaWords title = ArenaText.Get(ArenaTextKey.LoopTitle);
            ui.Text(panel, 20, 16, title.Main, 20, ArenaPalette.Ink, ArenaFontKind.Bold, null, -1, TextAnchor.UpperLeft, true);
            ui.Text(panel, 20, 22, title.Sub, 12, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, null, 380, TextAnchor.UpperRight)
                .style.letterSpacing = 2;
            ui.Box(panel, 29, 60, 2, 680, ArenaPalette.Ink);

            float y = BuildObserve(56);
            y = BuildThink(y + 10);
            y = BuildAct(y + 12);
            BuildReward(y + 12);
            ArenaWords foot = ArenaText.Get(ArenaTextKey.LoopFooter, 0);
            footer = ui.Text(panel, Left, 742, foot.Main, 13, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "loop-footer");
            footerEn = ui.Text(panel, Left, 760, foot.Sub, 11, ArenaPalette.InkFaint, ArenaFontKind.Medium, "loop-footer-en");
        }

        /// <summary>这个函数按这一帧重写右栏。</summary>
        public void Show(ArenaFrame frame)
        {
            ArenaDay day = frame.Day;
            ArenaWords foot = ArenaText.Get(ArenaTextKey.LoopFooter, frame.DayCount);
            // 还没有回合数据（没选模型）时，拿空数据拼出来的几句话一律不显示
            bool noData = frame.Feed == null;
            footer.text = noData ? "" : foot.Main;
            footerEn.text = noData ? "" : foot.Sub;
            ShowObserve(day, noData);
            ShowAct(frame);
            ShowReward(frame);
        }

        // ---- ① 看

        float BuildObserve(float y)
        {
            Step(1, y);
            ui.Pair(panel, Left, y, ArenaText.Get(ArenaTextKey.Observe), 17, ArenaPalette.Ink, 12);
            count = ui.Text(panel, Left, y + 4, "", 13, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "obs-count", Width, TextAnchor.UpperRight);
            VisualElement box = ui.Box(panel, Left, y + 30, Width, 44, ArenaPalette.Panel, "spark");
            ArenaUi.Border(box, 1.5f, ArenaPalette.Ink);
            ObservationGroup window = groups[0];
            float barWidth = (Width - 16) / window.Count;
            for (int i = 0; i < window.Count; i++) spark.Add(ui.Box(box, 7 + i * barWidth, 0, barWidth - 2, 0, ArenaPalette.SparkBar));
            ArenaWords caption = ArenaText.Get(ArenaTextKey.SparkCaption, window.Count);
            ui.Text(panel, Left, y + 77, caption.Main, 12, ArenaPalette.InkSoft, ArenaFontKind.SemiBold);
            ui.Text(panel, Left, y + 77, caption.Sub, 11, ArenaPalette.InkFaint, ArenaFontKind.Medium, null, Width, TextAnchor.UpperRight);
            ArenaWords note = ArenaText.Get(ArenaTextKey.RawNote);
            ui.Text(panel, Left, y + 94, note.Join(" · "), 11, ArenaPalette.InkFaint, ArenaFontKind.Medium, "raw-note");

            var returns = new List<ObservationGroup>();
            var others = new List<ObservationGroup>();
            foreach (ObservationGroup g in groups)
            {
                ArenaObservationRow row = ArenaText.Group(g.Name).row;
                if (row == ArenaObservationRow.Returns) returns.Add(g);
                else if (row == ArenaObservationRow.Others) others.Add(g);
            }
            float top = y + 112;
            if (returns.Count > 0)
            {
                VisualElement grid = ui.Box(panel, Left, top, Width, 40, ArenaPalette.Panel, "returns");
                ArenaUi.Border(grid, 1.5f, ArenaPalette.Ink);
                ArenaWords label = ArenaText.Get(ArenaTextKey.Returns);
                ui.Text(grid, 8, 3, label.Main, 14, ArenaPalette.InkSoft, ArenaFontKind.SemiBold);
                ui.Text(grid, 8, 20, label.Sub, 11, ArenaPalette.InkFaint, ArenaFontKind.Medium);
                float cell = (Width - 78) / returns.Count;
                for (int i = 0; i < returns.Count; i++)
                {
                    ArenaWords w = ArenaText.Get(ArenaText.Group(returns[i].Name).key);
                    ui.Text(grid, 74 + i * cell, 3, w.Join("·"), 11, ArenaPalette.InkFaint, ArenaFontKind.Mono, null, cell, TextAnchor.UpperCenter);
                    values[returns[i].Name] = ui.Text(grid, 74 + i * cell, 18, "", 13, ArenaPalette.Ink, ArenaFontKind.Mono,
                        $"obs-{returns[i].Name}", cell, TextAnchor.UpperCenter, true);
                }
                top += 46;
            }
            float colWidth = (Width - 14) / 2;
            int slots = others.Count + 1;
            for (int i = 0; i < slots; i++)
            {
                float x = Left + i % 2 * (colWidth + 14), ry = top + i / 2 * Row;
                ui.Box(panel, x, ry + Row - 1, colWidth, 1, ArenaPalette.Rule);
                if (i == others.Count)
                {
                    ArenaWords w = ArenaText.Get(ArenaTextKey.Total);
                    KeyName(x, ry, w);
                    total = ui.Text(panel, x, ry + 8, "", 13, ArenaPalette.Ink, ArenaFontKind.Mono, "obs-total", colWidth, TextAnchor.UpperRight, true);
                    continue;
                }
                KeyName(x, ry, ArenaText.Get(ArenaText.Group(others[i].Name).key));
                values[others[i].Name] = ui.Text(panel, x, ry + 7, "", 15, ArenaPalette.Ink, ArenaFontKind.Mono,
                    $"obs-{others[i].Name}", colWidth, TextAnchor.UpperRight, true);
            }
            int countReturns = returns.Count, countOthers = others.Count;
            TotalText = $"{groups[0].Count}+{countReturns}+{countOthers} = {groups[0].Count + countReturns + countOthers}";
            return top + (slots + 1) / 2 * Row;
        }

        string TotalText { get; set; }

        void KeyName(float x, float y, ArenaWords words)
        {
            // 英文的观测名比中文长，和右边的数同一行，所以英文画面用小一号的字
            ui.Text(panel, x, y + 1, words.Main, ArenaLayout.ByLanguage(14, 12), ArenaPalette.InkSoft, ArenaFontKind.SemiBold);
            ui.Text(panel, x, y + 17, words.Sub, 11, ArenaPalette.InkFaint, ArenaFontKind.Medium);
        }

        void ShowObserve(ArenaDay day, bool noData)
        {
            int size = 0;
            foreach (ObservationGroup g in groups) size += g.Count;
            ArenaWords seen = ArenaText.Get(ArenaTextKey.ObserveCount, size);
            count.text = noData ? "" : seen.Join(" ");
            total.text = noData ? ArenaTopBar.Blank : TotalText;
            ObservationGroup window = groups[0];
            float low = 0, high = 0;
            if (day != null)
                for (int i = 0; i < window.Count; i++)
                {
                    low = Math.Min(low, day.Observation[window.First + i]);
                    high = Math.Max(high, day.Observation[window.First + i]);
                }
            for (int i = 0; i < window.Count; i++)
            {
                // 观测里第 0 个是 1 小时前，第 31 个是 32 小时前；小图左边旧、右边新
                int k = window.First + window.Count - 1 - i;
                float v = day == null ? 0 : day.Observation[k];
                float h = high > low ? 5 + (v - low) / (high - low) * 27 : 5;
                spark[i].style.top = 38 - h;
                spark[i].style.height = h;
                spark[i].style.backgroundColor = i == window.Count - 1 ? ArenaPalette.Ink : ArenaPalette.SparkBar;
            }
            foreach (KeyValuePair<string, Label> pair in values)
            {
                ObservationGroup g = Find(pair.Key);
                float v = day == null ? 0 : day.Observation[g.First];
                pair.Value.text = day == null ? ArenaTopBar.Blank : ArenaFormat.Raw(v);
                if (ArenaText.Group(pair.Key).row == ArenaObservationRow.Returns)
                    pair.Value.style.color = day == null || v >= 0 ? ArenaPalette.UpText : ArenaPalette.DownText;
            }
        }

        ObservationGroup Find(string name)
        {
            foreach (ObservationGroup g in groups)
                if (g.Name == name) return g;
            throw new KeyNotFoundException(name);
        }

        // ---- ② 想

        float BuildThink(float y)
        {
            VisualElement box = ui.Box(panel, Left, y, Width, ArenaLayout.ThinkHeight, ArenaPalette.Panel, "think");
            ArenaUi.Border(box, 1.5f, ArenaPalette.Ink);
            Step(2, y + 20);
            ui.Pair(box, 12, 3, ArenaText.Get(ArenaTextKey.Think), 17, ArenaPalette.Ink, 12);
            ArenaWords line = ArenaText.Get(ArenaTextKey.ThinkLine);
            ui.Text(box, 12, 26, line.Main, 13, ArenaPalette.InkSoft, ArenaFontKind.SemiBold);
            ui.Text(box, 12, 44, line.Sub, 11, ArenaPalette.InkFaint, ArenaFontKind.Medium);
            Rect net = ArenaLayout.NetPicture;
            VisualElement picture = ui.Box(box, net.x, net.y, net.width, net.height, null, "think-net");
            picture.generateVisualContent += c => DrawNet(c.painter2D);
            float scale = net.width / ArenaLayout.NetDesignSize.x, middle = net.y + net.height / 2 - 9;
            ShapeLabel = ui.Text(box, net.x + ArenaLayout.NetInX * scale, middle, "", 14, ArenaPalette.Ink, ArenaFontKind.Mono, "think-shape", -1,
                TextAnchor.UpperLeft, true);
            ChoicesLabel = ui.Text(box, net.x + ArenaLayout.NetOutX * scale, middle, "", 14, ArenaPalette.AgentText, ArenaFontKind.Mono, "think-out", -1,
                TextAnchor.UpperLeft, true);
            return y + ArenaLayout.ThinkHeight;
        }

        /// <summary>小图左边那个数：模型一次看几个数。</summary>
        Label ShapeLabel { get; set; }
        /// <summary>小图右边那个数：模型一次在几个档位里选。</summary>
        Label ChoicesLabel { get; set; }

        /// <summary>
        /// 这个函数画「想」里那张神经网络小图。
        /// 三列圆点，前两列黄、最后一列蓝，相邻两列之间连线。
        /// 点的位置照设计稿 WarmMain 那张小图按比例缩。只是示意，不是模型真实的层数和宽度。
        /// </summary>
        static void DrawNet(Painter2D p)
        {
            Rect net = ArenaLayout.NetPicture;
            float sx = net.width / ArenaLayout.NetDesignSize.x, sy = net.height / ArenaLayout.NetDesignSize.y;
            Vector2[][] columns = ArenaLayout.NetDots;
            p.strokeColor = ArenaPalette.NetLine;
            p.lineWidth = 1;
            for (int c = 0; c + 1 < columns.Length; c++)
            foreach (Vector2 a in columns[c])
            foreach (Vector2 b in columns[c + 1])
            {
                p.BeginPath();
                p.MoveTo(new Vector2(a.x * sx, a.y * sy));
                p.LineTo(new Vector2(b.x * sx, b.y * sy));
                p.Stroke();
            }
            for (int c = 0; c < columns.Length; c++)
            {
                bool output = c == columns.Length - 1;
                foreach (Vector2 d in columns[c])
                {
                    p.fillColor = output ? ArenaPalette.Agent : ArenaPalette.Gold;
                    p.strokeColor = ArenaPalette.Ink;
                    p.lineWidth = 1.5f;
                    p.BeginPath();
                    p.Arc(new Vector2(d.x * sx, d.y * sy), (output ? 4.5f : 4f) * sx, 0, 360);
                    p.Fill();
                    p.Stroke();
                }
            }
        }

        // ---- ③ 选

        float BuildAct(float y)
        {
            Step(3, y);
            ui.Pair(panel, Left, y, ArenaText.Get(ArenaTextKey.Act), 17, ArenaPalette.Ink, 12);
            ArenaWords note = ArenaText.Get(ArenaTextKey.ActNote);
            ui.Text(panel, Left, y + 4, note.Join(" "), 13, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, null, Width, TextAnchor.UpperRight);
            float cell = (Width - 4 - 16) / 3;
            for (int i = 0; i < 3; i++)
            {
                VisualElement box = ui.Box(panel, Left + i * (cell + 8), y + 30, cell, 52, ArenaPalette.Panel, $"dial-{i}");
                ArenaUi.Border(box, 2, ArenaPalette.Ink);
                dial.Add(box);
                dialLabels.Add(ui.Text(box, 0, 8, "", 28, ArenaPalette.InkFaint, ArenaFontKind.Mono, null, cell - 4, TextAnchor.UpperCenter, true));
            }
            VisualElement track = ui.Box(panel, Left, y + 98, Width, 6, ArenaPalette.Track);
            ArenaUi.Border(track, 1, ArenaPalette.Ink);
            band = ui.Box(panel, Left, y + 92, 0, 18, ArenaPalette.Fade(ArenaPalette.Agent, 0.25f), "band");
            band.style.borderLeftWidth = 2;
            band.style.borderRightWidth = 2;
            band.style.borderLeftColor = ArenaPalette.AgentText;
            band.style.borderRightColor = ArenaPalette.AgentText;
            marker = ui.Box(panel, Left, y + 89, 4, 24, ArenaPalette.Ink, "position-marker");
            // 英文画面里这一行是整句，比中文长，用小一号的字
            actual = ui.Text(panel, Left, y + 118, "", ArenaLayout.ByLanguage(13, 11), ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "position-actual");
            ui.Text(panel, Left, y + 135, ArenaText.Get(ArenaTextKey.BandNote, "").Sub, 11, ArenaPalette.InkFaint, ArenaFontKind.Medium);
            return y + 150;
        }

        void ShowAct(ArenaFrame frame)
        {
            ArenaSession s = frame.Session;
            ArenaDay day = frame.Day;
            // 小图两边的数：看几个数、选几档；没有回合数据（没选模型）时不写
            ShapeLabel.text = frame.Feed == null ? "" : (frame.Day?.Observation.Count ?? Size()).ToString(System.Globalization.CultureInfo.InvariantCulture);
            ChoicesLabel.text = frame.Feed == null ? "" : s.Levels.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            for (int i = 0; i < dial.Count; i++)
            {
                bool on = day != null && day.Level == i;
                dialLabels[i].text = ArenaFormat.Percent(s.Levels[i], 0);
                dialLabels[i].style.color = on ? ArenaPalette.Panel : ArenaPalette.InkFaint;
                dial[i].style.backgroundColor = on ? ArenaPalette.Agent : ArenaPalette.Panel;
                dial[i].style.borderRightWidth = on ? 6 : 2;
                dial[i].style.borderBottomWidth = on ? 6 : 2;
            }
            band.style.display = day == null ? DisplayStyle.None : DisplayStyle.Flex;
            marker.style.display = band.style.display;
            ArenaWords note = ArenaText.Get(ArenaTextKey.BandNote, day == null ? ArenaTopBar.Blank : ArenaFormat.Percent(day.Agent.Position));
            actual.text = note.Main;
            if (day == null) return;
            band.style.left = Left + (float)(day.Target - s.Band) * Width;
            band.style.width = (float)(2 * s.Band) * Width;
            marker.style.left = Left + (float)day.Agent.Position * Width - 2;
        }

        int Size()
        {
            int size = 0;
            foreach (ObservationGroup g in groups) size += g.Count;
            return size;
        }

        // ---- ④ 得分

        void BuildReward(float y)
        {
            Step(4, y);
            ui.Pair(panel, Left, y, ArenaText.Get(ArenaTextKey.Reward), 17, ArenaPalette.Ink, 12);
            // 英文画面的公式和中英画面的英文小字一样长，所以用同样的 11 号字
            formulaZh = ui.Text(panel, Left + 90, y, "", ArenaLayout.ByLanguage(13, 11), ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "reward-formula", Width - 90, TextAnchor.UpperRight);
            formulaEn = ui.Text(panel, Left + 90, y + 18, "", 11, ArenaPalette.InkFaint, ArenaFontKind.Medium, "reward-formula-en", Width - 90, TextAnchor.UpperRight);
            rewardToday = ui.Text(panel, Left, y + 40, "", 30, ArenaPalette.AgentText, ArenaFontKind.Mono, "reward-today", 128, TextAnchor.UpperLeft, true);
            rewardTotal = ui.Text(panel, Left, y + 76, "", 13, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "reward-total");
            ui.Text(panel, Left, y + 93, ArenaText.Get(ArenaTextKey.RewardToday, "").Sub, 11, ArenaPalette.InkFaint, ArenaFontKind.Medium);
            VisualElement box = ui.Box(panel, Left + 142, y + 40, Width - 142, 62, ArenaPalette.Panel, "reward-bars");
            ArenaUi.Border(box, 1.5f, ArenaPalette.Ink);
            ui.Box(box, 0, 29, Width - 145, 1, ArenaPalette.Ink);
            float step = (Width - 150) / ArenaLayout.RewardBars;
            for (int i = 0; i < ArenaLayout.RewardBars; i++) rewardBars.Add(ui.Box(box, 3 + i * step, 29, Math.Max(2, step - 2), 0, ArenaPalette.Agent));
        }

        void ShowReward(ArenaFrame frame)
        {
            ModelTrainingSettings training = frame.Feed?.Training;
            ArenaWords formula = Formula(training);
            formulaZh.text = formula.Main;
            formulaEn.text = formula.Sub;
            ArenaDay day = frame.Day;
            bool known = day?.Reward != null;
            rewardToday.text = known ? ArenaFormat.Score(day.Reward.Value, 2) : ArenaTopBar.Blank;
            rewardToday.style.color = known && day.Reward.Value >= 0 ? ArenaPalette.AgentText : ArenaPalette.InkFaint;
            rewardTotal.text = ArenaText.Get(ArenaTextKey.RewardToday, known ? ArenaFormat.Score(day.RewardSum.Value, 1) : ArenaTopBar.Blank).Main;

            double most = 0.4;
            int last = frame.DayIndex;
            for (int i = 0; i < rewardBars.Count; i++)
            {
                int d = last - rewardBars.Count + 1 + i;
                if (d >= 0 && frame.Days[d].Reward.HasValue) most = Math.Max(most, Math.Abs(frame.Days[d].Reward.Value));
            }
            for (int i = 0; i < rewardBars.Count; i++)
            {
                int d = last - rewardBars.Count + 1 + i;
                double? v = d >= 0 ? frame.Days[d].Reward : null;
                float h = v.HasValue ? Math.Max(1, (float)(Math.Abs(v.Value) / most * 26)) : 0;
                rewardBars[i].style.height = h;
                rewardBars[i].style.top = v.HasValue && v.Value >= 0 ? 29 - h : 30;
                rewardBars[i].style.backgroundColor = v.HasValue && v.Value >= 0 ? ArenaPalette.Agent : ArenaPalette.RewardLoss;
            }
        }

        /// <summary>
        /// 这个函数把底座给的训练设置拼成「得分怎么算的」那行字。
        /// 举例：回撤系数 0.5、开关关 → 答「我的涨跌 − 0.5 × 回撤加深」；读不到设置 → 答「不知道训练时的设置」。
        /// </summary>
        public static ArenaWords Formula(ModelTrainingSettings training)
        {
            if (training == null || !training.Known) return ArenaText.Get(ArenaTextKey.RewardUnknown);
            ArenaWords text = ArenaText.Get(training.OpponentReward == true ? ArenaTextKey.RewardVsRival : ArenaTextKey.RewardOwn);
            if (training.RiskAversion > 0)
                text = ArenaWords.Concat(text, "", ArenaText.Get(ArenaTextKey.RewardRisk, ArenaFormat.Factor(training.RiskAversion.Value)));
            if (training.DrawdownPenalty > 0)
                text = ArenaWords.Concat(text, "", ArenaText.Get(ArenaTextKey.RewardDrawdown, ArenaFormat.Factor(training.DrawdownPenalty.Value)));
            return text;
        }

        /// <summary>这个函数在时间线上放第 <paramref name="number"/> 步的黑方块。</summary>
        void Step(int number, float y)
        {
            VisualElement box = ui.Box(panel, 18, y, 24, 24, ArenaPalette.Ink);
            ui.Text(box, 0, 3, number.ToString(System.Globalization.CultureInfo.InvariantCulture), 13, ArenaPalette.Background,
                ArenaFontKind.Mono, null, 24, TextAnchor.UpperCenter, true);
        }
    }
}
