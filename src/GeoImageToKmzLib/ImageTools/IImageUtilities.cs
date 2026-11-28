using GeoImageToKmzLib.Geometry;

namespace GeoImageToKmzLib.ImageTools;

public interface IImageUtilities
{
    Size GetImageSize(string inputPath);
    double GetQualityScore(string inputPath);
}
