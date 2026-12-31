namespace VRSchool.UI
{
    /// <summary>
    /// Afspraak voor alle zwevende tekst in VR (gedachten, meldingen, hints, de tekst na Start).
    /// Dicht bij de ogen (0,5 tot 1,2 m) moeten de ogen sterk naar binnen draaien en scherpstellen op iets heel nabij;
    /// in een Quest leest tekst het rustigst op ongeveer 1,5 tot 2,5 m (de lenzen focussen op ~1,5 tot 2 m).
    /// Tekst staat daarom minstens op <see cref="TextDistance"/> en schaalt mee met de afstand, zodat hij even groot
    /// in beeld blijft. De gsm in de hand valt hier niet onder.
    /// </summary>
    public static class ReadingComfort
    {
        public const float TextDistance = 1.8f;
    }
}
