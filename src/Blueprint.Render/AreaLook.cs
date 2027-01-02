namespace Blueprint.Render;

/// <summary>What an area on the ground stands for, in the order they are drawn (docs/power-and-robots.md §4).</summary>
public enum AreaLook
{
    /// <summary>Where a roboport's construction robots go: green, left out where a logistic area covers it.</summary>
    Construction,

    /// <summary>Where a roboport's logistic robots go: orange.</summary>
    Logistic,

    /// <summary>What a pole powers: blue.</summary>
    Power,
}
