using UltrasoundFFTStudio.Models;

namespace UltrasoundFFTStudio.Services;

/// <summary>
/// Calculate quality metrics for B-mode ultrasound images
/// SNR, CNR, GCNR, ENL, Resolution
/// </summary>
public class QualityMetricsCalculator
{
    /// <summary>
    /// Calculate SNR from target and background ROIs
    /// SNR = 20 * log10(mean_signal / std_background)
    /// </summary>
    public double CalculateSNR(double[,] image, ROI signalROI, ROI backgroundROI)
    {
        var signalPixels = GetROIPixels(image, signalROI);
        var backgroundPixels = GetROIPixels(image, backgroundROI);
        
        if (signalPixels.Length == 0 || backgroundPixels.Length == 0)
            return double.NaN;
        
        double meanSignal = signalPixels.Average();
        double stdBackground = StandardDeviation(backgroundPixels);
        
        if (stdBackground < 1e-10) return double.PositiveInfinity;
        
        return 20 * Math.Log10(Math.Abs(meanSignal) / stdBackground);
    }
    
    /// <summary>
    /// Calculate CNR (Contrast-to-Noise Ratio)
    /// CNR = |mean_target - mean_background| / sqrt((var_target + var_background) / 2)
    /// </summary>
    public double CalculateCNR(double[,] image, ROI targetROI, ROI backgroundROI)
    {
        var targetPixels = GetROIPixels(image, targetROI);
        var backgroundPixels = GetROIPixels(image, backgroundROI);
        
        if (targetPixels.Length == 0 || backgroundPixels.Length == 0)
            return double.NaN;
        
        double meanTarget = targetPixels.Average();
        double meanBackground = backgroundPixels.Average();
        double varTarget = Variance(targetPixels);
        double varBackground = Variance(backgroundPixels);
        
        double pooledStd = Math.Sqrt((varTarget + varBackground) / 2);
        
        if (pooledStd < 1e-10) return double.PositiveInfinity;
        
        return 20 * Math.Log10(Math.Abs(meanTarget - meanBackground) / pooledStd);
    }
    
    /// <summary>
    /// Calculate GCNR (Generalized Contrast-to-Noise Ratio)
    /// Based on histogram overlap between target and background
    /// GCNR = 1 - overlap
    /// </summary>
    public double CalculateGCNR(double[,] image, ROI targetROI, ROI backgroundROI, int numBins = 100)
    {
        var targetPixels = GetROIPixels(image, targetROI);
        var backgroundPixels = GetROIPixels(image, backgroundROI);
        
        if (targetPixels.Length == 0 || backgroundPixels.Length == 0)
            return double.NaN;
        
        // Find global range
        double minVal = Math.Min(targetPixels.Min(), backgroundPixels.Min());
        double maxVal = Math.Max(targetPixels.Max(), backgroundPixels.Max());
        double range = maxVal - minVal;
        
        if (range < 1e-10) return 0;
        
        // Create histograms
        var histTarget = new double[numBins];
        var histBackground = new double[numBins];
        
        foreach (double val in targetPixels)
        {
            int bin = (int)Math.Clamp((val - minVal) / range * (numBins - 1), 0, numBins - 1);
            histTarget[bin]++;
        }
        
        foreach (double val in backgroundPixels)
        {
            int bin = (int)Math.Clamp((val - minVal) / range * (numBins - 1), 0, numBins - 1);
            histBackground[bin]++;
        }
        
        // Normalize to PDF
        for (int i = 0; i < numBins; i++)
        {
            histTarget[i] /= targetPixels.Length;
            histBackground[i] /= backgroundPixels.Length;
        }
        
        // Calculate overlap (minimum of normalized histograms)
        double overlap = 0;
        for (int i = 0; i < numBins; i++)
        {
            overlap += Math.Min(histTarget[i], histBackground[i]);
        }
        
        return 1 - overlap;
    }
    
    /// <summary>
    /// Calculate ENL (Equivalent Number of Looks) - speckle quality metric
    /// ENL = mean² / variance (higher is better, less speckle)
    /// </summary>
    public double CalculateENL(double[,] image, ROI roi)
    {
        var pixels = GetROIPixels(image, roi);
        
        if (pixels.Length == 0)
            return double.NaN;
        
        double mean = pixels.Average();
        double variance = Variance(pixels);
        
        if (variance < 1e-10) return double.PositiveInfinity;
        
        return (mean * mean) / variance;
    }
    
    /// <summary>
    /// Estimate resolution from point spread function
    /// Returns FWHM (Full Width at Half Maximum) in pixels
    /// </summary>
    public (double axial, double lateral) EstimateResolution(double[,] image, int pointX, int pointZ, double pixelSizeX, double pixelSizeZ)
    {
        int rows = image.GetLength(0);
        int cols = image.GetLength(1);
        
        // Find peak near specified location
        int searchRadius = 10;
        double maxVal = double.MinValue;
        int peakX = pointX, peakZ = pointZ;
        
        for (int z = Math.Max(0, pointZ - searchRadius); z < Math.Min(rows, pointZ + searchRadius); z++)
        {
            for (int x = Math.Max(0, pointX - searchRadius); x < Math.Min(cols, pointX + searchRadius); x++)
            {
                if (image[z, x] > maxVal)
                {
                    maxVal = image[z, x];
                    peakX = x;
                    peakZ = z;
                }
            }
        }
        
        double halfMax = maxVal / 2;
        
        // Measure axial FWHM (along Z)
        double axialFWHM = MeasureFWHM(image, peakX, peakZ, 0, 1, halfMax, rows) * pixelSizeZ;
        
        // Measure lateral FWHM (along X)
        double lateralFWHM = MeasureFWHM(image, peakX, peakZ, 1, 0, halfMax, cols) * pixelSizeX;
        
        return (axialFWHM, lateralFWHM);
    }
    
    private double MeasureFWHM(double[,] image, int peakX, int peakZ, int dx, int dz, double halfMax, int limit)
    {
        int rows = image.GetLength(0);
        int cols = image.GetLength(1);
        
        // Search in positive direction
        int posCount = 0;
        for (int i = 1; i < limit; i++)
        {
            int x = peakX + i * dx;
            int z = peakZ + i * dz;
            if (x < 0 || x >= cols || z < 0 || z >= rows) break;
            if (image[z, x] < halfMax) break;
            posCount++;
        }
        
        // Search in negative direction
        int negCount = 0;
        for (int i = 1; i < limit; i++)
        {
            int x = peakX - i * dx;
            int z = peakZ - i * dz;
            if (x < 0 || x >= cols || z < 0 || z >= rows) break;
            if (image[z, x] < halfMax) break;
            negCount++;
        }
        
        return posCount + negCount + 1;
    }
    
    /// <summary>
    /// Calculate all metrics for given image and ROIs
    /// </summary>
    public QualityMetrics CalculateAllMetrics(double[,] image, ROI? targetROI, ROI? backgroundROI)
    {
        var metrics = new QualityMetrics();
        
        if (targetROI != null && backgroundROI != null)
        {
            metrics.SNR = CalculateSNR(image, targetROI, backgroundROI);
            metrics.CNR = CalculateCNR(image, targetROI, backgroundROI);
            metrics.GCNR = CalculateGCNR(image, targetROI, backgroundROI);
        }
        
        if (backgroundROI != null)
        {
            metrics.ENL = CalculateENL(image, backgroundROI);
        }
        
        return metrics;
    }
    
    /// <summary>
    /// Calculate basic image statistics
    /// </summary>
    public ImageStatistics CalculateImageStatistics(double[,] image)
    {
        int rows = image.GetLength(0);
        int cols = image.GetLength(1);
        
        var pixels = new double[rows * cols];
        int idx = 0;
        double min = double.MaxValue, max = double.MinValue;
        double sum = 0;
        
        for (int z = 0; z < rows; z++)
        {
            for (int x = 0; x < cols; x++)
            {
                double val = image[z, x];
                pixels[idx++] = val;
                sum += val;
                min = Math.Min(min, val);
                max = Math.Max(max, val);
            }
        }
        
        double mean = sum / pixels.Length;
        double variance = Variance(pixels);
        
        return new ImageStatistics
        {
            Mean = mean,
            Min = min,
            Max = max,
            StandardDeviation = Math.Sqrt(variance),
            Variance = variance,
            DynamicRange = max - min
        };
    }
    
    private double[] GetROIPixels(double[,] image, ROI roi)
    {
        int rows = image.GetLength(0);
        int cols = image.GetLength(1);
        
        var pixels = new List<double>();
        
        // Convert ROI coordinates to pixel indices (assuming image is already normalized)
        // This is a simplified version - in practice you'd convert from physical coordinates
        int centerX = (int)(roi.CenterX * cols);
        int centerZ = (int)(roi.CenterZ * rows);
        int radiusX = (int)(roi.RadiusX * cols);
        int radiusZ = (int)(roi.RadiusZ * rows);
        
        for (int z = Math.Max(0, centerZ - radiusZ); z < Math.Min(rows, centerZ + radiusZ); z++)
        {
            for (int x = Math.Max(0, centerX - radiusX); x < Math.Min(cols, centerX + radiusX); x++)
            {
                // Ellipse check
                double dx = (x - centerX) / (double)radiusX;
                double dz = (z - centerZ) / (double)radiusZ;
                if (dx * dx + dz * dz <= 1)
                {
                    pixels.Add(image[z, x]);
                }
            }
        }
        
        return pixels.ToArray();
    }
    
    private double Variance(double[] values)
    {
        if (values.Length < 2) return 0;
        
        double mean = values.Average();
        return values.Sum(v => (v - mean) * (v - mean)) / (values.Length - 1);
    }
    
    private double StandardDeviation(double[] values)
    {
        return Math.Sqrt(Variance(values));
    }
}

/// <summary>
/// Basic image statistics
/// </summary>
public class ImageStatistics
{
    public double Mean { get; set; }
    public double Min { get; set; }
    public double Max { get; set; }
    public double StandardDeviation { get; set; }
    public double Variance { get; set; }
    public double DynamicRange { get; set; }
    
    public override string ToString()
    {
        return $"Mean: {Mean:F3} | σ: {StandardDeviation:F3} | Range: [{Min:F3}, {Max:F3}]";
    }
}

