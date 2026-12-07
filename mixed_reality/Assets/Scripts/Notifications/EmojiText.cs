using TMPro;

namespace VRSchool.Notifications
{
    /// <summary>
    /// LiberationSans heeft geen emoji. Met een TMP sprite-asset (sprites genoemd naar de Unicode-code, bv. "1f602")
    /// worden de emoji als sprite getoond; zonder die asset (of ontbreekt een sprite) als teksttekens.
    /// De berichtdata zelf bevat altijd de echte emoji.
    /// </summary>
    public static class EmojiText
    {
        static readonly (string emoji, string sprite, string fallback)[] Known =
        {
            ("❤️", "2764", "<3"),
            ("❤", "2764", "<3"),
            ("\U0001F602", "1f602", "XD"),
            ("\U0001F605", "1f605", "^^'"),
        };

        public static string Format(string text, TMP_SpriteAsset sprites)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;
            foreach (var (emoji, sprite, fallback) in Known)
            {
                if (!text.Contains(emoji, System.StringComparison.Ordinal))
                    continue;
                var available = sprites != null && sprites.GetSpriteIndexFromName(sprite) >= 0;
                text = text.Replace(emoji, available ? $"<sprite name=\"{sprite}\">" : fallback);
            }
            return text;
        }
    }
}
