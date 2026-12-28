using GreenT.HornyScapes;
using GreenT.Types;
using StripClub.Model;
using StripClub.Model.Data;
using Zenject;

namespace HornyVillaPatches;

internal sealed partial class PanelData
{
    private static void SetWalletIcon(Row row, DiContainer services, SimpleCurrency.CurrencyKey key)
    {
        var kind = key.CurrencyType;
        row.Icon = () => {
            var settings = services.TryResolve<GameSettings>()?.CurrencySettings;
            if (settings == null) return null;
            if (settings.TryGetValue(key, out var exact) && exact != null && exact.Sprite) return exact.Sprite;
            if (kind == CurrencyType.Contracts) return null;
            var common = new SimpleCurrency.CurrencyKey(kind, new CompositeIdentificator(0));
            return settings.TryGetValue(common, out var fallback) ? fallback?.Sprite : null;
        };
    }
}
