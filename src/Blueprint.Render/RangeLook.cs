namespace Blueprint.Render;

/// <summary>How a turret's range is drawn, in the order they are drawn (docs/turret-range.md §4).</summary>
public enum RangeLook
{
    /// <summary>A placed turret's, with another in hand: red.</summary>
    Placed,

    /// <summary>Artillery's: a fainter red.</summary>
    Artillery,

    /// <summary>The turret's under the cursor or in hand: green.</summary>
    Own,
}
