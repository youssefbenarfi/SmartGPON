// ============================================================
// SmartGPON — Helpers/RazorHelpers.cs
// Helpers statiques partagés entre les vues Razor
// ============================================================
namespace SmartGPON.Helpers
{
    public static class RazorHelpers
    {
        /// <summary>Classe CSS de couleur pour la barre de progression.</summary>
        public static string ProgClass(decimal p) => p switch
        {
            <= 33  => "sg-prog-low",
            <= 66  => "sg-prog-mid",
            <  100 => "sg-prog-high",
            _      => "sg-prog-done"
        };
    }
}
