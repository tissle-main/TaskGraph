namespace TaskGraph.Web;

public enum ArrowMode { CrossLane, All, None }

internal static class Svg
{
    /// <summary>SVG numbers must use a dot whatever the UI culture is.</summary>
    public static string N(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    public static string N(decimal v) => N((double)v);

    /// <summary>"0,5" for people.</summary>
    public static string Human(decimal v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

    /// <summary>Ukrainian plural: 1 крок, 2 кроки, 5 кроків.</summary>
    public static string Plural(int n, string one, string few, string many) => (n % 10, n % 100) switch
    {
        (1, not 11) => one,
        (2 or 3 or 4, not (12 or 13 or 14)) => few,
        _ => many,
    };
}
