using System.Globalization;

using GeoImageToKmzLib.ImageTools;

using GeoImageToKmzMapEditor.Resources;

using OSGeo.GDAL;
using OSGeo.OSR;

namespace GeoImageToKmzMapEditor.Models;

public sealed class MapLayer
{
    public string Id { get; } = Guid.NewGuid().ToString("N");
    public string FilePath { get; }
    public string Name { get; }
    public long FileSizeBytes { get; }
    public string FileSizeFormatted { get; }

    public int PixelWidth { get; }
    public int PixelHeight { get; }
    public int BandCount { get; }
    public DataType DataType { get; }

    public double[] GeoTransform { get; } = new double[6];
    public string ProjectionWkt { get; }
    public string ProjectionName { get; }
    public string? DisplayProjectionWkt { get; private set; }
    public double[] DisplayGeoTransform { get; } = new double[6];
    public int DisplayPixelWidth { get; private set; }
    public int DisplayPixelHeight { get; private set; }
    public GeoExtent Extent { get; private set; }
    public double QualityScore { get; }

    public bool IsVisible { get; set; } = true;
    public double Opacity { get; set; } = 1.0;
    public int ZIndex { get; set; }

    public MapLayer(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException(Strings.ErrorGeoTiffNotFound, filePath);
        }

        FilePath = Path.GetFullPath(filePath);
        Name = Path.GetFileName(filePath);

        FileInfo fileInfo = new(FilePath);
        FileSizeBytes = fileInfo.Length;
        FileSizeFormatted = FormatBytes(FileSizeBytes);

        using Dataset dataset = GdalHelper.OpenDataset(FilePath, Access.GA_ReadOnly)
            ?? throw new InvalidOperationException(string.Format(CultureInfo.CurrentCulture, Strings.ErrorCouldNotOpenRaster, filePath));

        PixelWidth = dataset.RasterXSize;
        PixelHeight = dataset.RasterYSize;
        BandCount = dataset.RasterCount;

        if (dataset.RasterCount > 0)
        {
            using Band band = dataset.GetRasterBand(1);
            DataType = band.DataType;
        }

        try
        {
            dataset.GetGeoTransform(GeoTransform);
        }
        catch
        {
            // Ignored if GeoTransform cannot be retrieved
        }

        if (GeoTransform[1] == 0 && GeoTransform[5] == 0)
        {
            GeoTransform[0] = 0;
            GeoTransform[1] = 1;
            GeoTransform[2] = 0;
            GeoTransform[3] = PixelHeight;
            GeoTransform[4] = 0;
            GeoTransform[5] = -1;
        }

        ProjectionWkt = GdalHelper.GetProjectionWkt(dataset);
        ProjectionName = ExtractProjectionName(ProjectionWkt);
        Extent = CalculateExtent(GeoTransform, PixelWidth, PixelHeight);
        Array.Copy(GeoTransform, DisplayGeoTransform, GeoTransform.Length);
        DisplayPixelWidth = PixelWidth;
        DisplayPixelHeight = PixelHeight;
        DisplayProjectionWkt = ProjectionWkt;
        QualityScore = GdalHelper.CalculateQualityScore(dataset);
    }

    public void ConfigureDisplayProjection(string? targetProjectionWkt)
    {
        DisplayProjectionWkt = string.IsNullOrWhiteSpace(targetProjectionWkt) ? ProjectionWkt : targetProjectionWkt;
        if (string.IsNullOrWhiteSpace(ProjectionWkt) || string.IsNullOrWhiteSpace(DisplayProjectionWkt))
        {
            ResetDisplayGeometry();
            return;
        }

        using Dataset sourceDataset = GdalHelper.OpenDataset(FilePath, Access.GA_ReadOnly)
                                     ?? throw new InvalidOperationException($"Could not open source image '{FilePath}'.");
        Dataset displayDataset = CreateDisplayDataset(sourceDataset, out string? virtualPath);
        try
        {
            displayDataset.GetGeoTransform(DisplayGeoTransform);
            DisplayPixelWidth = displayDataset.RasterXSize;
            DisplayPixelHeight = displayDataset.RasterYSize;
            Extent = CalculateExtent(DisplayGeoTransform, DisplayPixelWidth, DisplayPixelHeight);
        }
        finally
        {
            if (!ReferenceEquals(displayDataset, sourceDataset))
            {
                displayDataset.Dispose();
            }

            if (virtualPath != null)
            {
                Gdal.Unlink(virtualPath);
            }
        }
    }

    internal Dataset CreateDisplayDataset(Dataset sourceDataset, out string? virtualPath)
    {
        virtualPath = null;
        if (string.IsNullOrWhiteSpace(ProjectionWkt) || string.IsNullOrWhiteSpace(DisplayProjectionWkt))
        {
            return sourceDataset;
        }

        using SpatialReference sourceSrs = new SpatialReference(ProjectionWkt);
        sourceSrs.SetAxisMappingStrategy(AxisMappingStrategy.OAMS_TRADITIONAL_GIS_ORDER);
        using SpatialReference displaySrs = new SpatialReference(DisplayProjectionWkt);
        displaySrs.SetAxisMappingStrategy(AxisMappingStrategy.OAMS_TRADITIONAL_GIS_ORDER);
        if (sourceSrs.IsSame(displaySrs, null) != 0)
        {
            return sourceDataset;
        }

        virtualPath = $"/vsimem/geowarp-{Id}-{Guid.NewGuid():N}.vrt";
        try
        {
            using GDALWarpAppOptions warpOptions = new(["-of", "VRT", "-t_srs", DisplayProjectionWkt, "-dstalpha", "-r", "bilinear"]);
            return Gdal.Warp(virtualPath, [sourceDataset], warpOptions, null, null)
                   ?? throw new InvalidOperationException($"Could not reproject '{FilePath}' for display.");
        }
        catch
        {
            Gdal.Unlink(virtualPath);
            virtualPath = null;
            throw;
        }
    }

    internal (double Px, double Py) DisplayGeoToPixel(double x, double y)
    {
        double det = (DisplayGeoTransform[1] * DisplayGeoTransform[5]) - (DisplayGeoTransform[2] * DisplayGeoTransform[4]);
        if (Math.Abs(det) < 1e-12)
        {
            return (0, 0);
        }

        double dx = x - DisplayGeoTransform[0];
        double dy = y - DisplayGeoTransform[3];

        double px = ((dx * DisplayGeoTransform[5]) - (dy * DisplayGeoTransform[2])) / det;
        double py = ((DisplayGeoTransform[1] * dy) - (DisplayGeoTransform[4] * dx)) / det;
        return (px, py);
    }

    private void ResetDisplayGeometry()
    {
        Array.Copy(GeoTransform, DisplayGeoTransform, GeoTransform.Length);
        DisplayPixelWidth = PixelWidth;
        DisplayPixelHeight = PixelHeight;
        Extent = CalculateExtent(DisplayGeoTransform, DisplayPixelWidth, DisplayPixelHeight);
    }

    public (double X, double Y) PixelToGeo(double px, double py)
    {
        double x = GeoTransform[0] + (px * GeoTransform[1]) + (py * GeoTransform[2]);
        double y = GeoTransform[3] + (px * GeoTransform[4]) + (py * GeoTransform[5]);
        return (x, y);
    }

    public (double Px, double Py) GeoToPixel(double x, double y)
    {
        double det = (GeoTransform[1] * GeoTransform[5]) - (GeoTransform[2] * GeoTransform[4]);
        if (Math.Abs(det) < 1e-12)
        {
            return (0, 0);
        }

        double dx = x - GeoTransform[0];
        double dy = y - GeoTransform[3];

        double px = ((dx * GeoTransform[5]) - (dy * GeoTransform[2])) / det;
        double py = ((GeoTransform[1] * dy) - (GeoTransform[4] * dx)) / det;
        return (px, py);
    }

    private static GeoExtent CalculateExtent(double[] gt, int width, int height)
    {
        double[] x =
        [
            gt[0],
            gt[0] + (width * gt[1]),
            gt[0] + (height * gt[2]),
            gt[0] + (width * gt[1]) + (height * gt[2])
        ];
        double[] y =
        [
            gt[3],
            gt[3] + (width * gt[4]),
            gt[3] + (height * gt[5]),
            gt[3] + (width * gt[4]) + (height * gt[5])
        ];

        double minX = x.Min();
        double maxX = x.Max();
        double minY = y.Min();
        double maxY = y.Max();

        if (maxX <= minX)
        {
            maxX = minX + Math.Max(1, width);
        }

        if (maxY <= minY)
        {
            maxY = minY + Math.Max(1, height);
        }

        return new GeoExtent(minX, minY, maxX, maxY);
    }

    private static string ExtractProjectionName(string wkt)
    {
        if (string.IsNullOrWhiteSpace(wkt))
        {
            return Strings.UnknownNoGeoreference;
        }

        try
        {
            using SpatialReference srs = new(wkt);
            string? name = srs.GetName();
            if (!string.IsNullOrWhiteSpace(name))
            {
                string? authCode = srs.GetAuthorityCode(null);
                string? authName = srs.GetAuthorityName(null);
                if (!string.IsNullOrWhiteSpace(authCode))
                {
                    return $"{name} ({authName}:{authCode})";
                }
                return name;
            }
        }
        catch
        {
            // Ignored if SRS parse fails
        }

        return Strings.GeoreferencedWkt;
    }

    private static string FormatBytes(long bytes)
    {
        string[] suffixes = ["B", "KB", "MB", "GB", "TB"];
        int order = 0;
        double len = bytes;
        while (len >= 1024 && order < suffixes.Length - 1)
        {
            order++;
            len /= 1024;
        }

        return $"{len:0.##} {suffixes[order]}";
    }
}
