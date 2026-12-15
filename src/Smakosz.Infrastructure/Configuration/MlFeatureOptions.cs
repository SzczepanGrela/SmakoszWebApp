namespace Smakosz.Infrastructure.Configuration;

public sealed class MlFeatureOptions
{
    public const string SectionName = "Features";
    public const string PublicConfigKey = "features.ml_enabled";

    public bool MlEnabled { get; set; } = true;
}
