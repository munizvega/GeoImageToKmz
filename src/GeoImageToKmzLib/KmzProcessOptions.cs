using GeoImageToKmzLib.ImageTools.Brighteners;
using GeoImageToKmzLib.ImageTools.GeoTransforming;
using GeoImageToKmzLib.ImageTools.Mergers;
using GeoImageToKmzLib.ImageTools.Resizers;
using GeoImageToKmzLib.ImageTools.Splitters;
using GeoImageToKmzLib.Kmz;

namespace GeoImageToKmzLib;

public record KmzProcessOptions
{
    public string? Language { get; set; }
    public KmzOptions Kmz { get; set; } = new();
    public ReprojectOptions Reproject { get; set; } = new();
    public MergeOptions Merge { get; set; } = new();
    public ResizeOptions Resize { get; set; } = new();
    public SplitOptions Split { get; set; } = new();
    public BrightenOptions Brighten { get; set; } = new();
}
