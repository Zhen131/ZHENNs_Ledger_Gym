// 这个文件放结算页的两块：左边的印章和任务，中间的对比表。
// 观战的回合结算（两列）和试玩的结算（三列）都用它，样子只写这一次。
// 它不算数：判定、门槛、离线几个点、每一列的数都取自底座的结算单（ArenaRoundReport、ArenaSideResult）。
// 这里只写成字；每行哪一列深、哪一列淡，是拿底座的几个数比一下大小。
// 一条决定：印章有三种（过关、出局、只计分），结算一出来就盖下来；出局时血条是灰的。
// 2026-12-03 定（W28 68B「做什么」第 3、6 条；69B 第 6 条为试玩抽成一处）。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using UnityEngine;
using UnityEngine.UIElements;
using Page = Gym.Runtime.Arena.ArenaLayout.Result;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是结算页左边那一栏：印章、任务、血条或收益条、离线几个点。</summary>
    public sealed class ArenaResultMission
    {
        readonly Label stampZh, stampEn, gateZh, gateEn, marginZh, marginEn;
        readonly VisualElement stamp, bar, fill, line;
        readonly ArenaTween press = new ArenaTween(ArenaMotion.StampSeconds);

        /// <summary>这个构造函数在 <paramref name="column"/> 里从上往下排好印章和任务；元素名都以 <paramref name="prefix"/> 开头。</summary>
        public ArenaResultMission(VisualElement column, ArenaUi ui, string prefix)
        {
            stamp = ArenaUi.Flow(column, FlexDirection.Column, $"{prefix}-stamp");
            stamp.style.alignSelf = Align.FlexStart;
            stamp.style.alignItems = Align.Center;
            ArenaUi.Border(stamp, Page.StampBorder, ArenaPalette.Ink);
            stamp.style.paddingTop = Page.StampPadTop;
            stamp.style.paddingBottom = Page.StampPadBottom;
            stamp.style.paddingLeft = Page.StampPadSide;
            stamp.style.paddingRight = Page.StampPadSide;
            stamp.style.marginTop = Page.StampMarginTop;
            stamp.style.marginLeft = Page.StampMarginLeft;
            stamp.style.rotate = new Rotate(ArenaLayout.Result.StampTilt);
            stampZh = ui.Inline(stamp, "", ArenaLayout.ByLanguage(Page.StampSize, Page.StampSizeEnglish), ArenaPalette.Ink, ArenaFontKind.Bold, true);
            stampZh.name = $"{prefix}-stamp-zh";
            stampZh.style.letterSpacing = Page.StampSpacing;
            stampEn = ui.Inline(stamp, "", Page.StampEnSize, ArenaPalette.Ink, ArenaFontKind.Bold, true);
            stampEn.name = $"{prefix}-stamp-en";
            stampEn.style.letterSpacing = Page.StampSpacing;

            VisualElement mission = ArenaUi.Flow(column, FlexDirection.Column, $"{prefix}-mission");
            mission.style.marginTop = Page.MissionMarginTop;
            ArenaWords head = ArenaText.Get(ArenaTextKey.Mission);
            ui.Inline(mission, head.JoinEnFirst(" · "), Page.MissionHeadSize, ArenaPalette.InkSoft, ArenaFontKind.Bold, true).style.letterSpacing = 2.8f;
            gateZh = ui.Inline(mission, "", Page.GateSize, ArenaPalette.Ink, ArenaFontKind.Bold, true);
            gateZh.name = $"{prefix}-gate";
            gateZh.style.marginTop = Page.LineGap;
            gateEn = ui.Inline(mission, "", Page.GateEnSize, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false);
            bar = ArenaUi.Flow(mission, FlexDirection.Row, $"{prefix}-bar");
            bar.style.height = ArenaLayout.Result.BarHeight;
            bar.style.marginTop = Page.LineGap;
            bar.style.backgroundColor = ArenaPalette.Track;
            ArenaUi.Border(bar, 2, ArenaPalette.Ink);
            fill = ui.Box(bar, 0, 0, 0, ArenaLayout.Result.BarHeight - 4, ArenaPalette.Agent, $"{prefix}-bar-fill");
            line = ui.Box(bar, 0, -8, 3, ArenaLayout.Result.BarHeight + 12, null, $"{prefix}-bar-line");
            for (int i = 0; i < 4; i++) ui.Box(line, 0, i * 9, 3, 5, ArenaPalette.DownText);
            marginZh = ui.Inline(mission, "", Page.MarginSize, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, true);
            marginZh.name = $"{prefix}-margin";
            marginZh.style.marginTop = Page.LineGap;
            marginZh.style.whiteSpace = WhiteSpace.Normal;
            marginEn = ui.Inline(mission, "", Page.MarginEnSize, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false);
            marginEn.style.whiteSpace = WhiteSpace.Normal;
        }

        /// <summary>印章盖下来的那个动效（测试读它的进度）。</summary>
        public ArenaTween StampPress => press;

        /// <summary>
        /// 这个函数按结算单写好这一栏，并从头播盖章的动效。
        /// 结算单 Agent 那一边是这一栏讲的那一方（观战是智能体，试玩是人），条用 <paramref name="colour"/>。
        /// </summary>
        public void Show(ArenaRoundReport report, Color colour)
        {
            ArenaVerdict verdict = report.Score.Verdict;
            ArenaWords stampWords = ArenaPages.VerdictWords(verdict);
            Color color = ArenaPages.VerdictColor(verdict);
            stampZh.text = stampWords.Main;
            ArenaUi.ShowSub(stampEn, stampWords);
            stampZh.style.color = color;
            stampEn.style.color = color;
            ArenaUi.Border(stamp, Page.StampBorder, color);
            stamp.style.backgroundColor = ArenaPages.VerdictBack(verdict);
            ShowMission(report, colour);
            press.Start();
            Place();
        }

        /// <summary>这个函数把盖章的动效往前推 <paramref name="seconds"/> 秒。</summary>
        public void Tick(float seconds)
        {
            press.Tick(seconds);
            Place();
        }

        /// <summary>这个函数让印章马上落定（截图用）。</summary>
        public void FinishMotion()
        {
            press.Finish();
            Place();
        }

        /// <summary>这个函数按动效的进度放印章：从放大、透明缩回原样、不透明，像盖下来。</summary>
        void Place()
        {
            float k = press.EaseOut;
            float scale = Mathf.Lerp(ArenaMotion.StampFromScale, 1, k);
            stamp.style.scale = new Scale(new Vector3(scale, scale, 1));
            stamp.style.opacity = Mathf.Clamp01(press.Progress * 2);
        }

        /// <summary>这个函数写任务、血条和离线几个点；出局时血条是灰的。</summary>
        void ShowMission(ArenaRoundReport report, Color colour)
        {
            ArenaThresholdKind kind = report.Round.Threshold;
            double? lineValue = report.Score.ThresholdValue;
            string value = ArenaPages.Tint(lineValue.HasValue ? ArenaFormat.Percent(lineValue.Value, 2) : ArenaTopBar.Blank, ArenaPalette.DownText);
            ArenaWords gate = kind == ArenaThresholdKind.Drawdown ? ArenaText.Get(ArenaTextKey.RuleDrawdown, value)
                : kind == ArenaThresholdKind.Return ? ArenaText.Get(ArenaTextKey.RuleReturn, value)
                : ArenaText.Get(ArenaTextKey.MissionScoreOnly);
            gateZh.text = gate.Main;
            ArenaUi.ShowSub(gateEn, gate);

            double worst = report.Agent.MaxDrawdown;
            (double fillShare, double? lineShare) = ArenaPages.MissionBar(kind, report.Agent.Return, worst, lineValue);
            bar.style.display = kind == ArenaThresholdKind.None ? DisplayStyle.None : DisplayStyle.Flex;
            fill.style.width = Length.Percent(100 * (float)fillShare);
            fill.style.backgroundColor = report.KnockedOut ? ArenaPalette.KnockedOut : colour;
            line.style.display = lineShare.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (lineShare.HasValue) line.style.left = Length.Percent(100 * (float)lineShare.Value);

            ArenaWords margin;
            double gap = report.ThresholdMargin ?? 0;
            string points = ArenaPages.Tint(ArenaFormat.Points(gap), report.KnockedOut ? ArenaPalette.DownText : ArenaPalette.UpText);
            if (kind == ArenaThresholdKind.Drawdown)
                margin = ArenaText.Get(report.KnockedOut ? ArenaTextKey.MarginBelow : ArenaTextKey.MarginAbove,
                    ArenaFormat.Drawdown(worst, 2), points);
            else if (kind == ArenaThresholdKind.Return)
                margin = ArenaText.Get(report.KnockedOut ? ArenaTextKey.ReturnBelow : ArenaTextKey.ReturnAbove,
                    ArenaFormat.SignedPercent(report.Agent.Return, 2), points);
            else margin = ArenaText.Get(ArenaTextKey.ScoreOnlyNote, ArenaFormat.Drawdown(worst, 2));
            marginZh.text = margin.Main;
            ArenaUi.ShowSub(marginEn, margin);
        }
    }

    /// <summary>对比表里的一列：表头的图、名字、颜色，元素名用的名字。</summary>
    public readonly struct ArenaResultColumn
    {
        /// <summary>这个构造函数记下一列的表头。</summary>
        public ArenaResultColumn(string name, Texture2D picture, ArenaWords title, Color color)
        {
            Name = name;
            Picture = picture;
            Title = title;
            Color = color;
        }

        /// <summary>元素名里用的名字，例如 agent、rival、player。</summary>
        public string Name { get; }
        /// <summary>表头的小头像；为 null 时不放。</summary>
        public Texture2D Picture { get; }
        /// <summary>表头的名字（中文在上、英文在下）。</summary>
        public ArenaWords Title { get; }
        /// <summary>名字的颜色。</summary>
        public Color Color { get; }
    }

    /// <summary>这个类是结算页中间的对比表：表头一行、七行名目，每一列一方。</summary>
    public sealed class ArenaResultTable
    {
        /// <summary>
        /// 七行的名目，按设计稿从上到下排。
        /// 依次是年底资产、收益、最深回撤、换档次数、买卖笔数、手续费、回合得分。
        /// </summary>
        static readonly ArenaTextKey[] RowKeys =
        {
            ArenaTextKey.RowEquity, ArenaTextKey.RowReturn, ArenaTextKey.RowMaxDrawdown, ArenaTextKey.RowShifts,
            ArenaTextKey.RowTrades, ArenaTextKey.RowFees, ArenaTextKey.RowScore,
        };

        readonly ArenaUi ui;
        readonly Label after;
        readonly List<Label[]> rows = new List<Label[]>();
        readonly int columns;

        /// <summary>
        /// 这个构造函数在 <paramref name="parent"/> 上建表：左上角（x, y），宽 <paramref name="width"/>，元素名以 <paramref name="prefix"/> 开头。
        /// 每一格的名字是 prefix-列名-行号，例如 result-agent-0。
        /// </summary>
        public ArenaResultTable(VisualElement parent, ArenaUi ui, string prefix, float x, float y, float width,
            IReadOnlyList<ArenaResultColumn> heads)
        {
            this.ui = ui;
            columns = heads.Count;
            VisualElement table = ArenaPages.Column(parent, x, y, width, $"{prefix}-table");
            table.style.backgroundColor = ArenaPalette.Panel;
            ArenaUi.Border(table, 3, ArenaPalette.Ink);
            table.style.borderRightWidth = 3 + ArenaLayout.CardShadow;
            table.style.borderBottomWidth = 3 + ArenaLayout.CardShadow;
            table.style.paddingTop = Page.TablePadTop;
            table.style.paddingBottom = Page.TablePadBottom;
            table.style.paddingLeft = Page.TablePadSide;
            table.style.paddingRight = Page.TablePadSide;

            VisualElement head = ArenaUi.Flow(table, FlexDirection.Row);
            head.style.alignItems = Align.Center;
            head.style.paddingBottom = Page.TableHeadGap;
            VisualElement label = Cell(head, ArenaLayout.Result.LabelColumn, false);
            after = ui.Inline(label, "", Page.AfterSize, ArenaPalette.InkSoft, ArenaFontKind.Bold, true);
            after.name = $"{prefix}-after";
            after.style.letterSpacing = 2;
            foreach (ArenaResultColumn c in heads) Heading(Cell(head, -1, true), c);

            for (int i = 0; i < RowKeys.Length; i++)
            {
                VisualElement row = ArenaUi.Flow(table, FlexDirection.Row, $"{prefix}-row-{i}");
                row.style.alignItems = Align.Center;
                row.style.height = ArenaLayout.Result.RowHeight;
                row.style.borderTopWidth = 1.5f;
                row.style.borderTopColor = ArenaPalette.TableRule;
                VisualElement name = Cell(row, ArenaLayout.Result.LabelColumn, false);
                ArenaWords words = ArenaText.Get(RowKeys[i]);
                Label rowName = ui.Inline(name, words.Main, Page.RowNameSize, ArenaPalette.Ink, ArenaFontKind.SemiBold, true);
                // 英文的行名比中文长，英文画面里让它折成两行。
                // 举例：Round score = return ÷ drawdown
                if (ArenaLanguage.EnglishOnly) rowName.style.whiteSpace = WhiteSpace.Normal;
                ui.SubInline(name, words, Page.RowNameEnSize, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false).style.letterSpacing = 0.6f;
                var cells = new Label[columns];
                for (int c = 0; c < columns; c++)
                {
                    cells[c] = ui.Inline(Cell(row, -1, true), "", Page.ValueSize, ArenaPalette.Ink, ArenaFontKind.Mono, true);
                    cells[c].name = $"{prefix}-{heads[c].Name}-{i}";
                }
                rows.Add(cells);
            }
        }

        /// <summary>这个函数读某一行某一列的字（测试用）：行 0 是年底资产，6 是回合得分。</summary>
        public string Cell(int row, int column) => rows[row][column].text;

        /// <summary>
        /// 这个函数写每一列的数，<paramref name="sides"/> 和建表时的列一一对应，<paramref name="days"/> 是这一回合走了几天。
        /// 哪一列最好就深色、其余淡色：资产、收益、得分高的好；回撤、换档、笔数、手续费少的好。
        /// 得分先四舍五入到 4 位小数再比，和底座判「谁的得分高」同一个舍法。
        /// </summary>
        public void Show(IReadOnlyList<ArenaSideResult> sides, int days)
        {
            if (sides.Count != columns) throw new ArgumentException($"the table has {columns} columns, got {sides.Count} sides");
            ArenaWords afterWords = ArenaText.Get(ArenaTextKey.AfterDays, days);
            after.text = afterWords.Join("\n");
            var scores = new double[columns];
            for (int c = 0; c < columns; c++) scores[c] = sides[c].RoundScore;
            int decimals = ArenaFormat.ScoreDecimals(scores);
            Write(0, sides, s => s.FinalEquity, s => ArenaFormat.Money(s.FinalEquity), true);
            Write(1, sides, s => s.Return, s => ArenaFormat.SignedPercent(s.Return, 2), true);
            Write(2, sides, s => s.MaxDrawdown, s => ArenaFormat.Percent(s.MaxDrawdown, 2), false);
            Write(3, sides, s => s.DialChanges, s => ArenaFormat.Count(s.DialChanges), false);
            Write(4, sides, s => s.Trades, s => ArenaFormat.Count(s.Trades), false);
            Write(5, sides, s => s.FeesPaid, s => ArenaFormat.Fee(s.FeesPaid), false);
            Write(6, sides, s => (double)ArenaScore.Round4(s.RoundScore), s => ArenaFormat.Plain(s.RoundScore, decimals), true);
        }

        /// <summary>这个函数写一行：每列的字，最好的那几列深色，其余淡色。</summary>
        void Write(int row, IReadOnlyList<ArenaSideResult> sides, Func<ArenaSideResult, double> value, Func<ArenaSideResult, string> text,
            bool higherIsBetter)
        {
            double best = higherIsBetter ? double.MinValue : double.MaxValue;
            foreach (ArenaSideResult s in sides) best = higherIsBetter ? Math.Max(best, value(s)) : Math.Min(best, value(s));
            for (int c = 0; c < columns; c++)
            {
                rows[row][c].text = text(sides[c]);
                rows[row][c].style.color = value(sides[c]) == best ? ArenaPalette.Ink : ArenaPalette.Loser;
            }
        }

        /// <summary>这个函数在表里放一格：给了宽度就定宽，否则平分剩下的地方。</summary>
        static VisualElement Cell(VisualElement row, float width, bool right)
        {
            VisualElement cell = ArenaUi.Flow(row, right ? FlexDirection.Row : FlexDirection.Column);
            if (width > 0) cell.style.width = width;
            else cell.style.flexGrow = 1;
            cell.style.flexBasis = width > 0 ? width : 0;
            if (!right) cell.style.alignItems = Align.FlexStart;
            if (right)
            {
                cell.style.justifyContent = Justify.FlexEnd;
                cell.style.alignItems = Align.Center;
                cell.style.paddingRight = Page.CellPadRight;
            }
            return cell;
        }

        /// <summary>这个函数放表头一列：小头像、名字（中文在上、英文在下）。</summary>
        void Heading(VisualElement cell, ArenaResultColumn column)
        {
            if (column.Picture != null)
            {
                var image = new Image { image = column.Picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                image.style.width = Page.HeadPicture;
                image.style.height = Page.HeadPicture;
                image.style.marginRight = Page.HeadPictureGap;
                cell.Add(image);
            }
            VisualElement words = ArenaUi.Flow(cell, FlexDirection.Column);
            words.style.alignItems = Align.FlexEnd;
            ui.Inline(words, column.Title.Main, Page.HeadSize, column.Color, ArenaFontKind.Bold, true);
            ui.SubInline(words, column.Title, Page.RowNameEnSize, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false).style.letterSpacing = 0.6f;
        }
    }
}
