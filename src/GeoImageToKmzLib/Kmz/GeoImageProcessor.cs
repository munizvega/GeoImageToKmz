#pragma warning disable IDE0055

using System.Collections.Concurrent;
using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

using GeoImageToKmzLib.Geometry;
using GeoImageToKmzLib.ImageTools;
using GeoImageToKmzLib.ImageTools.Brighteners;
using GeoImageToKmzLib.ImageTools.Exporters;
using GeoImageToKmzLib.ImageTools.GeoTransforming;
using GeoImageToKmzLib.ImageTools.Mergers;
using GeoImageToKmzLib.ImageTools.Resizers;
using GeoImageToKmzLib.ImageTools.Splitters;
using GeoImageToKmzLib.Resources;

using OSGeo.GDAL;
using OSGeo.OSR;

namespace GeoImageToKmzLib.Kmz;

public class GeoImageProcessor : IGeoImageProcessor
{
    private const int SelectedTilesProgressTotalSteps = 6;
    private readonly IImageResizer _imageResizer;
    private readonly IImageMerger _imageMerger;
    private readonly IImageSplitter _imageSplitter;
    private readonly IJpegExporter _jpegExporter;
    private readonly IMapReprojector _mapReprojector;
    private readonly IImageBrightener _imageBrightener;

    public GeoImageProcessor(IImageResizer imageResizer, IImageMerger imageMerger,
        IImageSplitter imageSplitter, IMapReprojector mapReprojector, IJpegExporter jpegExporter,
        IImageBrightener? imageBrightener = null)
    {
        ValidateConstructorParameters(imageResizer, imageMerger, imageSplitter, mapReprojector, jpegExporter);
        _imageResizer = imageResizer;
        _imageMerger = imageMerger;
        _imageSplitter = imageSplitter;
        _mapReprojector = mapReprojector;
        _jpegExporter = jpegExporter;
        _imageBrightener = imageBrightener ?? new GeoImageBrightenerLogger(new GeoImageBrightener());
    }

    public void ToKmz(IEnumerable<string> inputFilePaths,
        string outputFilePath,
        KmzProcessOptions? options = null,
        EpsgCode targetEpsg = EpsgCode.Wgs84,
        IProgress<string>? progress = null,
        IProgress<double>? detailedProgress = null,
        IProgress<ConversionProgressReport>? progressReport = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new KmzProcessOptions();
        ArgumentNullException.ThrowIfNull(inputFilePaths);

        if (!options.Split.HasCustomTileSize && options.Kmz.TileSize > 0)
        {
            options.Split = SplitOptionsBuilder.WithCreationOptions(options.Split.CreationOptions)
                .WithTileHeight(options.Kmz.TileSize)
                .WithColumnWidth(options.Kmz.TileSize);
        }

        List<string> inputFilePathsList = inputFilePaths.
            Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(Path.GetFullPath).Distinct().ToList();

        ValidateToKmzParameters(inputFilePathsList, outputFilePath);
        cancellationToken.ThrowIfCancellationRequested();

        string finalOutput = Path.GetFullPath(outputFilePath);
        string workspace = Path.GetFullPath(string.IsNullOrWhiteSpace(options.Kmz.WorkspacePath) ? Path.GetDirectoryName(finalOutput)! : options.Kmz.WorkspacePath);
        string runDirectory = Path.Combine(workspace, $"kmz-work-{Guid.NewGuid():N}");
        string wgs84Directory = Path.Combine(runDirectory, "wgs84");

        try
        {
            ConcurrentBag<string> wgs84Paths = new ConcurrentBag<string>();
            ReportProgress(progress, progressReport, ConversionProgressReport.ReprojectingImages());

            int totalInputs = inputFilePathsList.Count;
            double[] reprojectionProgress = new double[totalInputs];
            object progressLock = new();

            Parallel.ForEach(
                inputFilePathsList.Select((path, index) => (path, index)),
                new ParallelOptions { CancellationToken = cancellationToken },
                item =>
                {
                    IProgress<double>? itemProgress = detailedProgress == null
                        ? null
                        : new SynchronizedProgress<double>(val =>
                        {
                            lock (progressLock)
                            {
                                reprojectionProgress[item.index] = Math.Clamp(val, 0d, 1d);
                                double sum = 0;
                                for (int i = 0; i < totalInputs; i++)
                                {
                                    sum += reprojectionProgress[i];
                                }

                                detailedProgress.Report(sum / totalInputs);
                            }
                        });

                    string inputOutputDirectory = Path.Combine(wgs84Directory, $"input_{item.index.ToString("D5", CultureInfo.InvariantCulture)}");
                    wgs84Paths.Add(_mapReprojector.Reproject(item.path, inputOutputDirectory, targetEpsg, options.Reproject, itemProgress));
                });

            detailedProgress?.Report(1.0);
            string[] wgs84 = wgs84Paths.ToArray();

            string merged = wgs84.Length == 1 ? wgs84[0] : Path.Combine(runDirectory, "merged.tif");

            if (wgs84.Length > 1 && !File.Exists(merged))
            {
                cancellationToken.ThrowIfCancellationRequested();
                ReportProgress(progress, progressReport, ConversionProgressReport.MergingImages());
                _imageMerger.Merge(wgs84, merged, options.Merge, detailedProgress);
            }

            cancellationToken.ThrowIfCancellationRequested();
            ReportProgress(progress, progressReport, ConversionProgressReport.ResizingImage());
            double scale = CalculateScale(merged, options.Kmz);
            string resized = _imageResizer.Resize(merged, Path.Combine(runDirectory, "resized"), scale, options.Resize, detailedProgress);

            cancellationToken.ThrowIfCancellationRequested();
            ReportProgress(progress, progressReport, ConversionProgressReport.SplittingTiles());
            string[] tiles = _imageSplitter.Split(resized, Path.Combine(runDirectory, "tiles"), options.Split, detailedProgress).ToArray();
            if (tiles.Length > options.Kmz.MaxNumberOfTiles)
            {
                throw new InvalidOperationException(string.Format(CultureInfo.CurrentCulture, Strings.ErrorTooManyTiles, tiles.Length, options.Kmz.MaxNumberOfTiles));
            }

            cancellationToken.ThrowIfCancellationRequested();
            ReportProgress(progress, progressReport, ConversionProgressReport.BrighteningTiles());
            string brightTilesDirectory = Path.Combine(runDirectory, "bright-tiles");
            string[] brightTiles = new string[tiles.Length];
            int totalTilesToBrighten = tiles.Length;
            for (int i = 0; i < totalTilesToBrighten; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int tileIndex = i;
                IProgress<double>? tileProgress = detailedProgress == null
                    ? null
                    : new SynchronizedProgress<double>(val =>
                    {
                        double overall = (tileIndex + Math.Clamp(val, 0d, 1d)) / totalTilesToBrighten;
                        detailedProgress.Report(overall);
                    });

                brightTiles[i] = _imageBrightener.Brighten(tiles[i], brightTilesDirectory, options.Brighten, tileProgress);
            }

            detailedProgress?.Report(1.0);

            string jpegTilesDirectory = Path.Combine(runDirectory, "jpeg-tiles");
            Directory.CreateDirectory(jpegTilesDirectory);

            List<(string ImagePath, string GeoReferencePath)> jpegTiles = new();
            ReportProgress(progress, progressReport, ConversionProgressReport.ExportingJpeg());
            int totalTiles = brightTiles.Length;
            for (int i = 0; i < totalTiles; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string tile = brightTiles[i];
                string jpegPath = Path.Combine(jpegTilesDirectory, Path.GetFileNameWithoutExtension(tile) + ".jpg");
                int tileIndex = i;
                IProgress<double>? tileProgress = detailedProgress == null
                    ? null
                    : new SynchronizedProgress<double>(val =>
                    {
                        double overall = (tileIndex + Math.Clamp(val, 0d, 1d)) / totalTiles;
                        detailedProgress.Report(overall);
                    });

                _jpegExporter.Export(tile, jpegPath, options.Kmz.JpegQuality, tileProgress);
                jpegTiles.Add((jpegPath, tiles[i]));
            }

            detailedProgress?.Report(1.0);

            Directory.CreateDirectory(Path.GetDirectoryName(finalOutput)!);
            cancellationToken.ThrowIfCancellationRequested();
            ReportProgress(progress, progressReport, ConversionProgressReport.CreatingKmz());
            string kml = Path.Combine(runDirectory, "doc.kml");
            WriteKml(jpegTiles, kml);
            CreateKmzAtomically(kml, jpegTiles, finalOutput, inputFilePathsList);

            ReportProgress(progress, progressReport, ConversionProgressReport.Completed());
        }
        finally
        {
            if (Directory.Exists(runDirectory))
            {
                Directory.Delete(runDirectory, recursive: true);
            }
        }
    }

    public void ToKmzFromSelectedTiles(IEnumerable<string> inputFilePaths,
        string outputFilePath,
        IEnumerable<Rect> selectedTiles,
        KmzProcessOptions? options = null,
        EpsgCode targetEpsg = EpsgCode.Wgs84,
        IProgress<string>? progress = null,
        IProgress<double>? detailedProgress = null,
        IProgress<ConversionProgressReport>? progressReport = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new KmzProcessOptions();
        ArgumentNullException.ThrowIfNull(inputFilePaths);
        ArgumentNullException.ThrowIfNull(selectedTiles);

        List<Rect> selectedTilesList = selectedTiles.ToList();
        if (selectedTilesList.Count == 0)
        {
            throw new ArgumentException("At least one selected tile is required.", nameof(selectedTiles));
        }

        if (selectedTilesList.Count > options.Kmz.MaxNumberOfTiles)
        {
            throw new InvalidOperationException(string.Format(CultureInfo.CurrentCulture, Strings.ErrorTooManyTiles, selectedTilesList.Count, options.Kmz.MaxNumberOfTiles));
        }

        List<string> inputFilePathsList = inputFilePaths
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(Path.GetFullPath).Distinct().ToList();

        ValidateToKmzParameters(inputFilePathsList, outputFilePath);
        cancellationToken.ThrowIfCancellationRequested();

        string finalOutput = Path.GetFullPath(outputFilePath);
        string workspace = Path.GetFullPath(string.IsNullOrWhiteSpace(options.Kmz.WorkspacePath) ? Path.GetDirectoryName(finalOutput)! : options.Kmz.WorkspacePath);
        string runDirectory = Path.Combine(workspace, $"kmz-work-{Guid.NewGuid():N}");
        string wgs84Directory = Path.Combine(runDirectory, "wgs84");

        try
        {
            using SpatialReference wgs84Srs = new SpatialReference(string.Empty);
            wgs84Srs.ImportFromEPSG(4326);
            wgs84Srs.SetAxisMappingStrategy(AxisMappingStrategy.OAMS_TRADITIONAL_GIS_ORDER);

            List<string> relevantInputFilePaths = [];
            ReportSelectedTilesProgress(progress, progressReport, ConversionProgressReport.SearchingImages(), 1);
#pragma warning disable CA2000 // GDAL datasets are disposed by the using block below.
            foreach (string inputPath in inputFilePathsList)
            {
                using (Dataset sourceDataset = GdalHelper.OpenDataset(inputPath, Access.GA_ReadOnly)
                                                ?? throw new InvalidOperationException($"Could not open source image '{inputPath}'."))
                {
                    RasterBounds bounds = GetWgs84Bounds(sourceDataset, wgs84Srs);
                    if (selectedTilesList.Any(bounds.Intersects))
                    {
                        relevantInputFilePaths.Add(inputPath);
                    }
                }
            }
#pragma warning restore CA2000

            if (relevantInputFilePaths.Count == 0)
            {
                // Retain a source so selected tiles with no coverage can still be emitted as blank tiles.
                relevantInputFilePaths.Add(inputFilePathsList[0]);
            }

            ConcurrentBag<string> wgs84Paths = new();
            ReportSelectedTilesProgress(progress, progressReport, ConversionProgressReport.ReprojectingImages(), 2);

            int totalInputs = relevantInputFilePaths.Count;
            double[] reprojectionProgress = new double[totalInputs];
            object progressLock = new();

            Parallel.ForEach(
                relevantInputFilePaths.Select((path, index) => (path, index)),
                new ParallelOptions { CancellationToken = cancellationToken },
                item =>
                {
                    IProgress<double>? itemProgress = detailedProgress == null
                        ? null
                        : new SynchronizedProgress<double>(val =>
                        {
                            lock (progressLock)
                            {
                                reprojectionProgress[item.index] = Math.Clamp(val, 0d, 1d);
                                double sum = 0;
                                for (int i = 0; i < totalInputs; i++)
                                {
                                    sum += reprojectionProgress[i];
                                }

                                detailedProgress.Report(sum / totalInputs);
                            }
                        });

                    string inputOutputDirectory = Path.Combine(wgs84Directory, $"input_{item.index.ToString("D5", CultureInfo.InvariantCulture)}");
                    wgs84Paths.Add(_mapReprojector.Reproject(item.path, inputOutputDirectory, targetEpsg, options.Reproject, itemProgress));
                });

            detailedProgress?.Report(1.0);
            string[] wgs84 = wgs84Paths.ToArray();

            cancellationToken.ThrowIfCancellationRequested();
            ReportSelectedTilesProgress(progress, progressReport, ConversionProgressReport.SplittingTiles(), 3);
            string tilesDirectory = Path.Combine(runDirectory, "tiles");
            Directory.CreateDirectory(tilesDirectory);

            int tileSize = options.Kmz.TileSize > 0 ? options.Kmz.TileSize : 1024;
            List<string> tiles = new();
            int totalSelected = selectedTilesList.Count;

            List<(Dataset Dataset, RasterBounds Bounds, double Quality)> sourceDatasets = [];
            try
            {
                // Dataset ownership moves into this collection and is released by the enclosing finally block.
                #pragma warning disable CA2000
                foreach (string sourcePath in wgs84)
                {
                    Dataset? sourceDataset = null;
                    try
                    {
                        sourceDataset = Gdal.Open(sourcePath, Access.GA_ReadOnly)
                                        ?? throw new InvalidOperationException($"Could not open source image '{sourcePath}'.");
                        sourceDatasets.Add((sourceDataset, GetWgs84Bounds(sourceDataset, wgs84Srs), GdalHelper.CalculateQualityScore(sourceDataset)));
                        sourceDataset = null;
                    }
                    finally
                    {
                        sourceDataset?.Dispose();
                    }
                }
                #pragma warning restore CA2000

                sourceDatasets = sourceDatasets.OrderBy(source => source.Quality).ToList();
                cancellationToken.ThrowIfCancellationRequested();

                for (int i = 0; i < totalSelected; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Rect tileRect = selectedTilesList[i];
                    string tilePath = Path.Combine(tilesDirectory, $"tile_{i:D5}.tif");

                    Dataset[] tileSources = sourceDatasets
                        .Where(source => source.Bounds.Intersects(tileRect))
                        .Select(source => source.Dataset)
                        .ToArray();

                    if (tileSources.Length == 0)
                    {
                        // Keep the requested tile output even when no source covers it.
                        tileSources = [sourceDatasets[0].Dataset];
                    }

                    List<string> warpParams = (options.Merge with { CropRect = tileRect }).ToParameters().ToList();
                    int mergeMemoryIndex = warpParams.IndexOf("-wm");
                    if (mergeMemoryIndex >= 0)
                    {
                        warpParams.RemoveRange(mergeMemoryIndex, 2);
                    }

                    warpParams.AddRange(
                    [
                        "-ts", tileSize.ToString(CultureInfo.InvariantCulture),
                        tileSize.ToString(CultureInfo.InvariantCulture),
                        "-r", options.Reproject.ResamplingMethod ?? "cubicspline",
                        "-wm", options.Reproject.WarpMemory.ToString(CultureInfo.InvariantCulture)
                    ]);

                    using GDALWarpAppOptions warpAppOptions = new(warpParams.ToArray());
                    Gdal.GDALProgressFuncDelegate progressCallback = (complete, _, _) =>
                    {
                        detailedProgress?.Report((i + Math.Clamp(complete, 0d, 1d)) / totalSelected);
                        return 1;
                    };

                    using Dataset tileDataset = Gdal.Warp(tilePath, tileSources, warpAppOptions, progressCallback, null)
                        ?? throw new InvalidOperationException($"Could not extract tile '{tilePath}'.");

                    tiles.Add(tilePath);
                    detailedProgress?.Report((double)(i + 1) / totalSelected);
                }
            }
            finally
            {
                foreach ((Dataset dataset, _, _) in sourceDatasets)
                {
                    dataset.Dispose();
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            ReportSelectedTilesProgress(progress, progressReport, ConversionProgressReport.BrighteningTiles(), 4);
            string brightTilesDirectory = Path.Combine(runDirectory, "bright-tiles");
            string[] brightTiles = new string[tiles.Count];
            int totalTilesToBrighten = tiles.Count;
            for (int i = 0; i < totalTilesToBrighten; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int tileIndex = i;
                IProgress<double>? tileProgress = detailedProgress == null
                    ? null
                    : new SynchronizedProgress<double>(val =>
                    {
                        double overall = (tileIndex + Math.Clamp(val, 0d, 1d)) / totalTilesToBrighten;
                        detailedProgress.Report(overall);
                    });

                brightTiles[i] = _imageBrightener.Brighten(tiles[i], brightTilesDirectory, options.Brighten, tileProgress);
            }

            detailedProgress?.Report(1.0);

            string jpegTilesDirectory = Path.Combine(runDirectory, "jpeg-tiles");
            Directory.CreateDirectory(jpegTilesDirectory);

            List<(string ImagePath, string GeoReferencePath)> jpegTiles = new();
            ReportSelectedTilesProgress(progress, progressReport, ConversionProgressReport.ExportingJpeg(), 5);
            int totalTiles = brightTiles.Length;
            for (int i = 0; i < totalTiles; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string tile = brightTiles[i];
                string jpegPath = Path.Combine(jpegTilesDirectory, Path.GetFileNameWithoutExtension(tile) + ".jpg");
                int tileIndex = i;
                IProgress<double>? tileProgress = detailedProgress == null
                    ? null
                    : new SynchronizedProgress<double>(val =>
                    {
                        double overall = (tileIndex + Math.Clamp(val, 0d, 1d)) / totalTiles;
                        detailedProgress.Report(overall);
                    });

                _jpegExporter.Export(tile, jpegPath, options.Kmz.JpegQuality, tileProgress);
                jpegTiles.Add((jpegPath, tiles[i]));
            }

            detailedProgress?.Report(1.0);

            Directory.CreateDirectory(Path.GetDirectoryName(finalOutput)!);
            cancellationToken.ThrowIfCancellationRequested();
            ReportSelectedTilesProgress(progress, progressReport, ConversionProgressReport.CreatingKmz(), 6);
            string kml = Path.Combine(runDirectory, "doc.kml");
            WriteKml(jpegTiles, kml);
            CreateKmzAtomically(kml, jpegTiles, finalOutput, inputFilePathsList);

            ReportSelectedTilesProgress(progress, progressReport, ConversionProgressReport.Completed(), 6);
        }
        finally
        {
            if (Directory.Exists(runDirectory))
            {
                Directory.Delete(runDirectory, recursive: true);
            }
        }
    }

    private double CalculateScale(string merged, KmzOptions options)
    {
        using Dataset dataset = Gdal.Open(merged, Access.GA_ReadOnly) ?? throw new InvalidOperationException($"Could not open merged image '{merged}'.");

        // ResizeOptions serializes the scale as a whole percentage (P0). Test
        // those effective dimensions instead of using a square-root estimate;
        // the latter can produce a few extra border tiles after rounding.
        int requestedPercentage = Math.Clamp((int)Math.Floor(options.ResizeFactor * 100), 1, 100);
        for (int percentage = requestedPercentage; percentage >= 1; percentage--)
        {
            int width = Math.Max(1, (int)Math.Ceiling(dataset.RasterXSize * percentage / 100d));
            int height = Math.Max(1, (int)Math.Ceiling(dataset.RasterYSize * percentage / 100d));
            double tileCount = Math.Ceiling(width / (double)options.TileSize) * Math.Ceiling(height / (double)options.TileSize);
            if (tileCount <= options.MaxNumberOfTiles)
            {
                return percentage / 100d;
            }
        }

        return 0.01;
    }

    private static RasterBounds GetWgs84Bounds(Dataset dataset, SpatialReference wgs84Srs)
    {
        double[] geoTransform = new double[6];
        dataset.GetGeoTransform(geoTransform);

        string projection = GdalHelper.GetProjectionWkt(dataset);
        if (string.IsNullOrWhiteSpace(projection))
        {
            if (Math.Abs(geoTransform[0]) > 180 || Math.Abs(geoTransform[3]) > 90)
            {
                throw new InvalidOperationException("The image has no source coordinate system.");
            }

            wgs84Srs.ExportToWkt(out projection, null);
        }

        using SpatialReference sourceSrs = new SpatialReference(projection);
        sourceSrs.SetAxisMappingStrategy(AxisMappingStrategy.OAMS_TRADITIONAL_GIS_ORDER);

        using CoordinateTransformation? toWgs84 = sourceSrs.IsSame(wgs84Srs, null) != 0
            ? null
            : new CoordinateTransformation(sourceSrs, wgs84Srs);

        double minX = double.PositiveInfinity;
        double maxX = double.NegativeInfinity;
        double minY = double.PositiveInfinity;
        double maxY = double.NegativeInfinity;
        const int boundarySteps = 16;

        for (int step = 0; step <= boundarySteps; step++)
        {
            double fraction = (double)step / boundarySteps;
            AddPoint(fraction * dataset.RasterXSize, 0);
            AddPoint(fraction * dataset.RasterXSize, dataset.RasterYSize);
            AddPoint(0, fraction * dataset.RasterYSize);
            AddPoint(dataset.RasterXSize, fraction * dataset.RasterYSize);

            void AddPoint(double pixel, double line)
            {
                double[] point =
                [
                    geoTransform[0] + (pixel * geoTransform[1]) + (line * geoTransform[2]),
                    geoTransform[3] + (pixel * geoTransform[4]) + (line * geoTransform[5]),
                    0
                ];

                toWgs84?.TransformPoint(point);
                if (!double.IsFinite(point[0]) || !double.IsFinite(point[1]))
                {
                    return;
                }

                minX = Math.Min(minX, point[0]);
                maxX = Math.Max(maxX, point[0]);
                minY = Math.Min(minY, point[1]);
                maxY = Math.Max(maxY, point[1]);
            }
        }

        if (!double.IsFinite(minX) || !double.IsFinite(minY) || !double.IsFinite(maxX) || !double.IsFinite(maxY))
        {
            throw new InvalidOperationException("Could not determine the source image bounds in WGS84.");
        }

        return new RasterBounds(minX, minY, maxX, maxY);
    }

    private void ValidateConstructorParameters(IImageResizer imageResizer, IImageMerger imageMerger,
        IImageSplitter imageSplitter, IMapReprojector mapReprojector, IJpegExporter jpegExporter)
    {
        ArgumentNullException.ThrowIfNull(imageResizer);
        ArgumentNullException.ThrowIfNull(imageMerger);
        ArgumentNullException.ThrowIfNull(imageSplitter);
        ArgumentNullException.ThrowIfNull(mapReprojector);
        ArgumentNullException.ThrowIfNull(jpegExporter);
    }

    private void ValidateToKmzParameters(IEnumerable<string> inputFilePaths, string outputFilePath)
    {
        if (string.IsNullOrWhiteSpace(outputFilePath))
        {
            throw new ArgumentException("Output path cannot be empty.", nameof(outputFilePath));
        }

        if (outputFilePath.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
        {
            throw new ArgumentException("Output path contains invalid characters.", nameof(outputFilePath));
        }

        string? fileName = Path.GetFileName(outputFilePath);
        if (string.IsNullOrWhiteSpace(fileName) || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("Output file name contains invalid characters.", nameof(outputFilePath));
        }

        string[] inputs = inputFilePaths.Where(p => !string.IsNullOrWhiteSpace(p)).Select(Path.GetFullPath).ToArray();
        if (inputs.Length == 0 || inputs.Any(p => !File.Exists(p)))
        {
            throw new ArgumentException("At least one existing input image is required.", nameof(inputFilePaths));
        }

        KmzOutputPathValidator.ValidateDoesNotOverwriteInputs(inputs, outputFilePath);
    }

    private static void CreateKmzAtomically(
        string kmlPath,
        IReadOnlyList<(string ImagePath, string GeoReferencePath)> jpegTiles,
        string outputPath,
        IEnumerable<string> inputFilePaths)
    {
        string outputDirectory = Path.GetDirectoryName(outputPath)!;
        string temporaryOutputPath = Path.Combine(
            outputDirectory,
            $".{Path.GetFileName(outputPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            using (ZipArchive archive = ZipFile.Open(temporaryOutputPath, ZipArchiveMode.Create))
            {
                archive.CreateEntryFromFile(kmlPath, "doc.kml", CompressionLevel.Optimal);
                foreach ((string imagePath, _) in jpegTiles)
                {
                    archive.CreateEntryFromFile(imagePath, $"files/{Path.GetFileName(imagePath)}", CompressionLevel.Optimal);
                }
            }

            KmzOutputPathValidator.ValidateDoesNotOverwriteInputs(inputFilePaths, outputPath);
            File.Move(temporaryOutputPath, outputPath, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(temporaryOutputPath))
                {
                    File.Delete(temporaryOutputPath);
                }
            }
            catch (IOException)
            {
                // Preserve the original conversion error if temporary cleanup fails.
            }
            catch (UnauthorizedAccessException)
            {
                // Preserve the original conversion error if temporary cleanup fails.
            }
        }
    }

    private static void WriteKml(IEnumerable<(string ImagePath, string GeoReferencePath)> tiles, string outputPath)
    {
        XNamespace ns = "http://www.opengis.net/kml/2.2";
        XDocument document = new(new XDeclaration("1.0", "utf-8", null), new XElement(ns + "kml", new XElement(ns + "Document")));
        XElement root = document.Root!.Element(ns + "Document")!;
        foreach ((string imagePath, string geoReferencePath) in tiles)
        {
            using Dataset dataset = Gdal.Open(geoReferencePath, Access.GA_ReadOnly) ?? throw new InvalidOperationException($"Could not open tile '{geoReferencePath}'.");
            double[] gt = new double[6]; dataset.GetGeoTransform(gt);
            double[] xs = [gt[0], gt[0] + dataset.RasterXSize * gt[1], gt[0] + dataset.RasterYSize * gt[2], gt[0] + dataset.RasterXSize * gt[1] + dataset.RasterYSize * gt[2]];
            double[] ys = [gt[3], gt[3] + dataset.RasterXSize * gt[4], gt[3] + dataset.RasterYSize * gt[5], gt[3] + dataset.RasterXSize * gt[4] + dataset.RasterYSize * gt[5]];
            XElement overlay = new(ns + "GroundOverlay",
                new XElement(ns + "name", Path.GetFileNameWithoutExtension(imagePath)),
                new XElement(ns + "Icon", new XElement(ns + "href", $"files/{Path.GetFileName(imagePath)}")),
                new XElement(ns + "LatLonBox",
                    new XElement(ns + "north", ys.Max().ToString(CultureInfo.InvariantCulture)),
                    new XElement(ns + "south", ys.Min().ToString(CultureInfo.InvariantCulture)),
                    new XElement(ns + "east", xs.Max().ToString(CultureInfo.InvariantCulture)),
                    new XElement(ns + "west", xs.Min().ToString(CultureInfo.InvariantCulture))));
            root.Add(overlay);
        }
        XmlWriterSettings settings = new()
        {
            Indent = true,
            IndentChars = "    ",
            NewLineChars = Environment.NewLine,
            NewLineHandling = NewLineHandling.Replace,
            OmitXmlDeclaration = false
        };
        using XmlWriter writer = XmlWriter.Create(outputPath, settings);
        document.Save(writer);
    }

    private readonly record struct RasterBounds(double MinX, double MinY, double MaxX, double MaxY)
    {
        public bool Intersects(Rect rect)
        {
            double tileMinX = Math.Min(rect.TopLeft.X, rect.BottomRight.X);
            double tileMaxX = Math.Max(rect.TopLeft.X, rect.BottomRight.X);
            double tileMinY = Math.Min(rect.TopLeft.Y, rect.BottomRight.Y);
            double tileMaxY = Math.Max(rect.TopLeft.Y, rect.BottomRight.Y);

            return MinX <= tileMaxX && MaxX >= tileMinX && MinY <= tileMaxY && MaxY >= tileMinY;
        }
    }

    private static void ReportSelectedTilesProgress(IProgress<string>? progress, IProgress<ConversionProgressReport>? progressReport, ConversionProgressReport report, int stepNumber)
    {
        ReportProgress(progress, progressReport, report with { StepNumber = stepNumber, TotalSteps = SelectedTilesProgressTotalSteps });
    }

    private static void ReportProgress(IProgress<string>? progress, IProgress<ConversionProgressReport>? progressReport, ConversionProgressReport report)
    {
        progress?.Report(report.Description);
        progressReport?.Report(report);
    }

    private sealed class SynchronizedProgress<T>(Action<T> action) : IProgress<T>
    {
        public void Report(T value) => action(value);
    }
}
