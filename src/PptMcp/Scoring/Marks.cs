namespace PptMcp.Scoring;

/// <summary>检查条目的类别：交付错误、需播放核对的动画、由设计者判断的建议。</summary>
internal enum MarkKind
{
    Suggestion,
    Error,
    Motion,
}

internal sealed record Mark(string Why, int[]? Shapes = null, MarkKind Kind = MarkKind.Suggestion);

/// <summary>阈值只决定是否提示，不累计审美分数或排名。</summary>
internal sealed class Marks : List<Mark>
{
    public void When(bool condition, string why, IEnumerable<int>? shapes = null)
    {
        if (condition)
        {
            Note(why, shapes);
        }
    }

    public void Note(string why, IEnumerable<int>? shapes = null) => Add(new Mark(why, Ids(shapes)));

    public void Error(string why, IEnumerable<int>? shapes = null) => Add(new Mark(why, Ids(shapes), MarkKind.Error));

    public void Motion(string why, IEnumerable<int>? shapes = null) => Add(new Mark(why, Ids(shapes), MarkKind.Motion));

    public IEnumerable<Mark> OfKind(MarkKind kind) => this.Where(m => m.Kind == kind);

    private static int[]? Ids(IEnumerable<int>? shapes) => shapes?.Distinct().ToArray() is { Length: > 0 } ids ? ids : null;
}
