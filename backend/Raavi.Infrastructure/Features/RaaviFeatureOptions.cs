namespace Raavi.Infrastructure.Features;

public sealed class RaaviFeatureOptions
{
    public const string Section = "Raavi:Features";

    public bool Wiki { get; set; } = true;

    public bool Whiteboards { get; set; } = true;

    public bool Slides { get; set; } = true;

    public bool Databases { get; set; } = true;

    public bool Calendar { get; set; } = true;

    public bool Tasks { get; set; } = true;

    public bool Workflows { get; set; } = true;

    public bool Collaboration { get; set; } = true;

    public bool Automation { get; set; } = true;

    public bool AI { get; set; } = true;

    public bool ConfluenceImport { get; set; } = true;

    public bool TryGet(string featureKey, out bool enabled)
    {
        switch (featureKey)
        {
            case Raavi.Application.Abstractions.Features.RaaviFeatures.Wiki:
                enabled = Wiki;
                return true;
            case Raavi.Application.Abstractions.Features.RaaviFeatures.Whiteboards:
                enabled = Whiteboards;
                return true;
            case Raavi.Application.Abstractions.Features.RaaviFeatures.Slides:
                enabled = Slides;
                return true;
            case Raavi.Application.Abstractions.Features.RaaviFeatures.Databases:
                enabled = Databases;
                return true;
            case Raavi.Application.Abstractions.Features.RaaviFeatures.Calendar:
                enabled = Calendar;
                return true;
            case Raavi.Application.Abstractions.Features.RaaviFeatures.Tasks:
                enabled = Tasks;
                return true;
            case Raavi.Application.Abstractions.Features.RaaviFeatures.Workflows:
                enabled = Workflows;
                return true;
            case Raavi.Application.Abstractions.Features.RaaviFeatures.Collaboration:
                enabled = Collaboration;
                return true;
            case Raavi.Application.Abstractions.Features.RaaviFeatures.Automation:
                enabled = Automation;
                return true;
            case Raavi.Application.Abstractions.Features.RaaviFeatures.Ai:
                enabled = AI;
                return true;
            case Raavi.Application.Abstractions.Features.RaaviFeatures.ConfluenceImport:
                enabled = ConfluenceImport;
                return true;
            default:
                enabled = false;
                return false;
        }
    }
}