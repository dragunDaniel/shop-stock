namespace ShopStock;

/// <summary>Texts that more than one page shows.</summary>
public static class Display
{
    public static string Units(int units) => units switch
    {
        0 => "Sin stock",
        1 => "1 unidad",
        _ => $"{units:N0} unidades",
    };

    /// <param name="daysLeft">Days until the last one on which it can be sold, or null if it does not expire.</param>
    public static string Expiry(int? daysLeft) => daysLeft switch
    {
        null => "No vence",
        < -1 => $"Venció hace {-daysLeft:N0} días",
        -1 => "Venció ayer",
        0 => "Vence hoy",
        1 => "Vence mañana",
        <= 60 => $"Vence en {daysLeft} días",
        // The date is always next to this text.
        _ => "Vence el",
    };
}
