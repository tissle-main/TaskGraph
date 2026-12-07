namespace TaskGraph.Web;

public enum ArrowMode { CrossLane, All, None }

internal static class Svg
{
    /// <summary>SVG numbers must use a dot whatever the UI culture is.</summary>
    public static string N(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    public static string N(decimal v) => N((double)v);

    /// <summary>"0,5" for people.</summary>
    public static string Human(decimal v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
}
