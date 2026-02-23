using MudBlazor;

namespace Accounting.Web.Theme;

public static class AppTheme
{
    public static MudTheme Current { get; } = new()
    {
        Typography = new Typography
        {
            Default = new DefaultTypography
            {
                FontFamily = ["Inter", "Segoe UI", "Roboto", "Helvetica Neue", "Arial", "sans-serif"]
            },
            H4 = new H4Typography
            {
                FontWeight = "700",
                LetterSpacing = "-0.02em"
            },
            H5 = new H5Typography
            {
                FontWeight = "700",
                LetterSpacing = "-0.01em"
            },
            Subtitle1 = new Subtitle1Typography
            {
                FontWeight = "600"
            }
        },
        PaletteLight = new PaletteLight
        {
            Primary = "#2563EB",
            Secondary = "#0D9488",
            Tertiary = "#6366F1",
            Surface = "#FFFFFF",
            Background = "#F8FAFC",
            AppbarBackground = "#FFFFFF",
            AppbarText = "#0F172A",
            TextPrimary = "#0F172A",
            TextSecondary = "#475569",
            Divider = "rgba(15,23,42,0.10)"
        },
        PaletteDark = new PaletteDark
        {
            Primary = "#60A5FA",
            Secondary = "#2DD4BF",
            Tertiary = "#A78BFA",
            Surface = "#111827",
            Background = "#0B1220",
            AppbarBackground = "#0B1220",
            AppbarText = "#E2E8F0",
            TextPrimary = "#E2E8F0",
            TextSecondary = "#A8B3C7",
            Divider = "rgba(148,163,184,0.2)"
        },
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "14px"
        }
    };
}
