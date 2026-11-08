using System.Xml.Linq;
using PptMcp.Gvml;

namespace PptMcp.Builders;

/// <summary>
/// 动画关键帧：把文稿另存一份副本并隐藏打开，按时间线把每一帧的状态（显示 / 隐藏、段落、图表构建步、
/// 位移缩放旋转）应用到副本上逐帧导出。用户的文稿完全不动：不闪烁、不进撤销记录，副本用完即删。
/// </summary>
internal static class AnimationPreview
{
    // 逐点设置图表格式比较慢，数据点超过这个数时图表只按整体显示 / 隐藏
    private const int MaxChartPoints = 120;

    /// <summary>隐藏打开副本，逐帧应用状态并导出 PNG。</summary>
    public static List<(AnimFrame Frame, byte[] Png)> Render(Application app, string copyPath, int slideIndex,
        AnimationTimeline timeline, IReadOnlyList<AnimFrame> frames, int width, int height)
    {
        var png = Path.Combine(Path.GetTempPath(), $"pptmcp-frame-{Guid.NewGuid():N}.png");
        var alerts = app.DisplayAlerts;
        Presentation? copy = null;
        try
        {
            app.DisplayAlerts = PpAlertLevel.ppAlertsNone;
            copy = app.Presentations.Open(copyPath, MsoTriState.msoTrue, MsoTriState.msoFalse, MsoTriState.msoFalse);
            var slide = copy.Slides[slideIndex];
            var shapes = new Dictionary<int, Shape>();
            foreach (Shape shape in slide.Shapes)
            {
                shapes[shape.Id] = shape;
            }

            var painter = new FramePainter(shapes, timeline.Charts);
            var result = new List<(AnimFrame, byte[])>();
            foreach (var frame in frames)
            {
                painter.Apply(frame);
                slide.Export(png, "PNG", width, height);
                result.Add((frame, File.ReadAllBytes(png)));
            }

            return result;
        }
        finally
        {
            // 关闭副本失败也要恢复用户的提示设置
            try
            {
                if (copy != null)
                {
                    copy.Saved = MsoTriState.msoTrue;
                    copy.Close();
                }
            }
            finally
            {
                app.DisplayAlerts = alerts;
                try
                {
                    File.Delete(png);
                }
                catch (IOException)
                {
                    // 临时目录里的残留无害
                }
            }
        }
    }

    /// <summary>
    /// 把一帧的状态应用到副本上。改动前先记下原值，元素重新出现时恢复原值，而不是假设默认值。
    /// </summary>
    private sealed class FramePainter(Dictionary<int, Shape> shapes, Dictionary<int, ChartSteps> charts)
    {
        private readonly Dictionary<int, (float Left, float Top, float Width, float Height, float Rotation)> _geometry = [];
        private readonly Dictionary<(int Shape, int Paragraph), MsoTriState> _bullets = [];
        private readonly Dictionary<(int Shape, int Series, int Point), (MsoTriState Fill, MsoTriState Line, MsoTriState Label)> _chartFormats = [];

        public void Apply(AnimFrame frame)
        {
            foreach (var (id, state) in frame.States)
            {
                if (!shapes.TryGetValue(id, out var shape))
                {
                    continue;
                }

                shape.Visible = Ppt.Tri(state.Visible);
                if (!state.Visible)
                {
                    continue;
                }

                ApplyGeometry(id, shape, state);
                ApplyParagraphs(id, shape, state);
                if (state.ChartShown >= 0 && charts.TryGetValue(id, out var steps))
                {
                    ApplyChart(id, shape, steps, state.ChartShown);
                }
            }
        }

        private void ApplyGeometry(int id, Shape shape, ShapeState state)
        {
            if (!_geometry.TryGetValue(id, out var original))
            {
                if (!state.Moved)
                {
                    return;
                }

                original = (shape.Left, shape.Top, shape.Width, shape.Height, shape.Rotation);
                _geometry[id] = original;
                shape.LockAspectRatio = MsoTriState.msoFalse;
            }

            var width = original.Width * state.ScaleX;
            var height = original.Height * state.ScaleY;
            shape.Width = width;
            shape.Height = height;
            shape.Left = original.Left + (original.Width - width) / 2 + state.Dx;
            shape.Top = original.Top + (original.Height - height) / 2 + state.Dy;
            shape.Rotation = ((original.Rotation + state.Rotation) % 360 + 360) % 360;
        }

        private void ApplyParagraphs(int id, Shape shape, ShapeState state)
        {
            var touched = _bullets.Keys.Where(k => k.Shape == id).Select(k => k.Paragraph).Union(state.HiddenParagraphs).ToList();
            foreach (var paragraph in touched)
            {
                var range = shape.TextFrame2.TextRange.Paragraphs[paragraph, 1];
                var bullet = range.ParagraphFormat.Bullet;
                if (!_bullets.TryGetValue((id, paragraph), out var originalBullet))
                {
                    originalBullet = bullet.Visible;
                    _bullets[(id, paragraph)] = originalBullet;
                }

                // 隐藏文字填充而不是删字，段落仍占位，版面不变
                var hidden = state.HiddenParagraphs.Contains(paragraph);
                range.Font.Fill.Visible = Ppt.Tri(!hidden);
                bullet.Visible = hidden ? MsoTriState.msoFalse : originalBullet;
            }
        }

        private void ApplyChart(int id, Shape shape, ChartSteps steps, int shown)
        {
            if (steps.Mode == null)
            {
                return;
            }

            var chart = shape.Chart;
            var seriesCount = ((SeriesCollection)chart.SeriesCollection()).Count;
            if (seriesCount == 0)
            {
                return;
            }

            var pointCount = ((Points)((Series)chart.SeriesCollection(1)).Points()).Count;
            var elementsShown = shown - (steps.Background ? 1 : 0);
            for (var s = 1; s <= seriesCount; s++)
            {
                var series = (Series)chart.SeriesCollection(s);
                if (steps.Mode == "series")
                {
                    SetVisible((id, s, 0), () => series.Format,
                        series.HasDataLabels ? () => ((DataLabels)series.DataLabels()).Format : null, s <= elementsShown);
                    continue;
                }

                if (seriesCount * pointCount > MaxChartPoints)
                {
                    continue;
                }

                for (var j = 1; j <= pointCount; j++)
                {
                    var step = steps.Mode switch
                    {
                        "category" => j - 1,
                        "seriesElements" => (s - 1) * pointCount + j - 1,
                        _ => (j - 1) * seriesCount + s - 1,
                    };
                    var point = (Point)series.Points(j);
                    SetVisible((id, s, j), () => point.Format, point.HasDataLabel ? () => point.DataLabel.Format : null, step < elementsShown);
                }
            }

            // 图表从隐藏切到显示后紧接着改格式，不刷新的话导出的还是旧画面
            chart.Refresh();
        }


        /// <summary>
        /// 显示 / 隐藏一个系列或数据点（连同数据标签）。格式对象每次现取：访问过数据标签的格式后，
        /// 之前取到的数据点格式对象会失效，再读 Fill 报 E_NOINTERFACE（已实测）。
        /// </summary>
        private void SetVisible((int, int, int) key, Func<ChartFormat> format, Func<ChartFormat>? label, bool visible)
        {
            if (!_chartFormats.TryGetValue(key, out var original))
            {
                original = (Ppt.Try(() => format().Fill.Visible), Ppt.Try(() => format().Line.Visible),
                    label == null ? default : Ppt.Try(() => label().TextFrame2.TextRange.Font.Fill.Visible));
                _chartFormats[key] = original;
            }

            // 折线图的系列没有填充，面积图的点没有线条，设置失败的部分忽略
            Ppt.Try(() => format().Fill.Visible = visible ? original.Fill : MsoTriState.msoFalse);
            Ppt.Try(() => format().Line.Visible = visible ? original.Line : MsoTriState.msoFalse);
            if (label != null)
            {
                Ppt.Try(() => label().TextFrame2.TextRange.Font.Fill.Visible = visible ? original.Label : MsoTriState.msoFalse);
            }
        }
    }
}
