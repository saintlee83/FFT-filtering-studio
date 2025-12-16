using System.Numerics;
using MathNet.Numerics.IntegralTransforms;
using UltrasoundFFTStudio.Models;
using SkiaSharp;

namespace UltrasoundFFTStudio.Services;

/// <summary>
/// Delay-And-Sum (DAS) Beamformer for ultrasound image reconstruction
/// Implements plane-wave compounding with apodization
/// Optimized with parallel processing and cubic interpolation
/// </summary>
public class BeamFormer
{
    // Precomputed element positions
    private double[]? _elementX;
    private double[]? _elementZ;
    private int _numChannels;
    
    /// <summary>
    /// Initialize element positions from probe geometry
    /// </summary>
    private void InitializeElementPositions(float[,] probeGeometry)
    {
        int rows = probeGeometry.GetLength(0);
        int cols = probeGeometry.GetLength(1);
        bool isTransposed = rows == 3 && cols > 3;
        
        _numChannels = isTransposed ? cols : rows;
        _elementX = new double[_numChannels];
        _elementZ = new double[_numChannels];
        
        for (int ch = 0; ch < _numChannels; ch++)
        {
            if (isTransposed)
            {
                _elementX[ch] = probeGeometry[0, ch];
                _elementZ[ch] = probeGeometry[2, ch];
            }
            else
            {
                _elementX[ch] = probeGeometry[ch, 0];
                _elementZ[ch] = probeGeometry[ch, 2];
            }
        }
    }
    
    /// <summary>
    /// Perform DAS beamforming on IQ data with parallel processing
    /// </summary>
    public double[,] BeamformIQ(
        UltrasoundDataset dataset,
        ScanGrid scan,
        int[] planeWaveIndices,
        PipelineSettings settings,
        IProgress<double>? progress = null)
    {
        if (dataset.Data == null || dataset.ProbeGeometry == null)
            throw new InvalidOperationException("Dataset not properly initialized");
        
        InitializeElementPositions(dataset.ProbeGeometry);
        
        int pixelsX = scan.PixelsX;
        int pixelsZ = scan.PixelsZ;
        
        var beamformedData = new Complex[pixelsZ, pixelsX];
        var lockObj = new object();
        
        double fs = dataset.SamplingFrequency;
        double t0 = dataset.InitialTime;
        double dt = 1.0 / fs;
        double c0 = dataset.SoundSpeed;
        double rxFNumber = settings.ReceiveFNumber;
        
        int totalPW = planeWaveIndices.Length;
        int completedPW = 0;
        
        Console.WriteLine($">>> IQ Beamforming: {pixelsX}x{pixelsZ} pixels, {totalPW} plane waves");
        
        foreach (int pwIndex in planeWaveIndices)
        {
            double angle = dataset.Angles != null && pwIndex < dataset.Angles.Length 
                ? dataset.Angles[pwIndex] : 0;
            double cosAngle = Math.Cos(angle);
            double sinAngle = Math.Sin(angle);
            
            // Parallel processing over depth (z)
            Parallel.For(0, pixelsZ, iz =>
            {
                double z = scan.ZAxis[iz];
                double rxAperture = z / rxFNumber;
                
                for (int ix = 0; ix < pixelsX; ix++)
                {
                    double x = scan.XAxis[ix];
                    double txDelay = (z * cosAngle + x * sinAngle) / c0;
                    
                    Complex pixelValue = Complex.Zero;
                    double apodSum = 0;
                    
                    for (int ch = 0; ch < _numChannels; ch++)
                    {
                        double dx = _elementX![ch] - x;
                        double dz = _elementZ![ch] - z;
                        double rxDelay = Math.Sqrt(dx * dx + dz * dz) / c0;
                        double totalTime = txDelay + rxDelay + t0;
                        
                        double apodDistance = Math.Abs(_elementX[ch] - x);
                        double apod = ComputeApodization(apodDistance, rxAperture, settings.ApodizationType);
                        
                        if (apod > 0)
                        {
                            Complex sample = InterpolateCubicIQ(dataset.Data, ch, pwIndex, 0, totalTime, t0, dt, dataset.Samples);
                            pixelValue += apod * sample;
                            apodSum += apod;
                        }
                    }
                    
                    if (apodSum > 0)
                    {
                        lock (lockObj)
                        {
                            beamformedData[iz, ix] += pixelValue / apodSum;
                        }
                    }
                }
            });
            
            completedPW++;
            progress?.Report((double)completedPW / totalPW);
        }
        
        // Compute envelope
        var envelope = new double[pixelsZ, pixelsX];
        for (int iz = 0; iz < pixelsZ; iz++)
        for (int ix = 0; ix < pixelsX; ix++)
            envelope[iz, ix] = beamformedData[iz, ix].Magnitude;
        
        Console.WriteLine(">>> IQ Beamforming complete");
        return envelope;
    }
    
    /// <summary>
    /// Perform DAS beamforming on RF data with Hilbert envelope detection
    /// </summary>
    public double[,] BeamformRF(
        UltrasoundDataset dataset,
        ScanGrid scan,
        int[] planeWaveIndices,
        PipelineSettings settings,
        IProgress<double>? progress = null)
    {
        if (dataset.Data == null || dataset.ProbeGeometry == null)
            throw new InvalidOperationException("Dataset not properly initialized");
        
        InitializeElementPositions(dataset.ProbeGeometry);
        
        int pixelsX = scan.PixelsX;
        int pixelsZ = scan.PixelsZ;
        
        var beamformedData = new double[pixelsZ, pixelsX];
        
        double fs = dataset.SamplingFrequency;
        double t0 = dataset.InitialTime;
        double dt = 1.0 / fs;
        double c0 = dataset.SoundSpeed;
        double rxFNumber = settings.ReceiveFNumber;
        
        int totalPW = planeWaveIndices.Length;
        int completedPW = 0;
        
        Console.WriteLine($">>> RF Beamforming: {pixelsX}x{pixelsZ} pixels, {totalPW} plane waves, {_numChannels} channels");
        
        foreach (int pwIndex in planeWaveIndices)
        {
            double angle = dataset.Angles != null && pwIndex < dataset.Angles.Length 
                ? dataset.Angles[pwIndex] : 0;
            double cosAngle = Math.Cos(angle);
            double sinAngle = Math.Sin(angle);
            
            // Parallel processing over depth (z)
            var localSum = new double[pixelsZ, pixelsX];
            
            Parallel.For(0, pixelsZ, iz =>
            {
                double z = scan.ZAxis[iz];
                double rxAperture = z / rxFNumber;
                
                for (int ix = 0; ix < pixelsX; ix++)
                {
                    double x = scan.XAxis[ix];
                    double txDelay = (z * cosAngle + x * sinAngle) / c0;
                    
                    double pixelValue = 0;
                    double apodSum = 0;
                    
                    for (int ch = 0; ch < _numChannels; ch++)
                    {
                        double dx = _elementX![ch] - x;
                        double dz = _elementZ![ch] - z;
                        double rxDelay = Math.Sqrt(dx * dx + dz * dz) / c0;
                        double totalTime = txDelay + rxDelay + t0;
                        
                        double apodDistance = Math.Abs(_elementX[ch] - x);
                        double apod = ComputeApodization(apodDistance, rxAperture, settings.ApodizationType);
                        
                        if (apod > 0)
                        {
                            double sample = InterpolateCubicRF(dataset.Data, ch, pwIndex, 0, totalTime, t0, dt, dataset.Samples);
                            pixelValue += apod * sample;
                            apodSum += apod;
                        }
                    }
                    
                    if (apodSum > 0)
                        localSum[iz, ix] = pixelValue / apodSum;
                }
            });
            
            // Accumulate
            for (int iz = 0; iz < pixelsZ; iz++)
            for (int ix = 0; ix < pixelsX; ix++)
                beamformedData[iz, ix] += localSum[iz, ix];
            
            completedPW++;
            progress?.Report((double)completedPW / totalPW);
            Console.WriteLine($">>> PW {completedPW}/{totalPW} complete (angle={angle * 180 / Math.PI:F1}°)");
        }
        
        Console.WriteLine(">>> Computing Hilbert envelope...");
        var envelope = ComputeEnvelope2D(beamformedData);
        
        Console.WriteLine(">>> RF Beamforming complete");
        return envelope;
    }
    
    /// <summary>
    /// Cubic Catmull-Rom interpolation for IQ data
    /// </summary>
    private Complex InterpolateCubicIQ(Complex[,,,] data, int ch, int pw, int frame, 
        double time, double t0, double dt, int numSamples)
    {
        double idx = (time - t0) / dt;
        int i1 = (int)Math.Floor(idx);
        double t = idx - i1;
        
        // Boundary check
        if (i1 < 1 || i1 >= numSamples - 2)
        {
            // Fall back to linear or zero
            if (i1 >= 0 && i1 < numSamples - 1)
            {
                var v0 = data[i1, ch, pw, frame];
                var v1 = data[i1 + 1, ch, pw, frame];
                return v0 * (1 - t) + v1 * t;
            }
            return Complex.Zero;
        }
        
        // Catmull-Rom spline coefficients
        var p0 = data[i1 - 1, ch, pw, frame];
        var p1 = data[i1, ch, pw, frame];
        var p2 = data[i1 + 1, ch, pw, frame];
        var p3 = data[i1 + 2, ch, pw, frame];
        
        double t2 = t * t;
        double t3 = t2 * t;
        
        // Catmull-Rom interpolation
        return 0.5 * (
            (2 * p1) +
            (-p0 + p2) * t +
            (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 +
            (-p0 + 3 * p1 - 3 * p2 + p3) * t3
        );
    }
    
    /// <summary>
    /// Cubic Catmull-Rom interpolation for RF data
    /// </summary>
    private double InterpolateCubicRF(Complex[,,,] data, int ch, int pw, int frame,
        double time, double t0, double dt, int numSamples)
    {
        double idx = (time - t0) / dt;
        int i1 = (int)Math.Floor(idx);
        double t = idx - i1;
        
        // Boundary check
        if (i1 < 1 || i1 >= numSamples - 2)
        {
            if (i1 >= 0 && i1 < numSamples - 1)
            {
                double v0 = data[i1, ch, pw, frame].Real;
                double v1 = data[i1 + 1, ch, pw, frame].Real;
                return v0 * (1 - t) + v1 * t;
            }
            return 0;
        }
        
        // Catmull-Rom spline
        double p0 = data[i1 - 1, ch, pw, frame].Real;
        double p1 = data[i1, ch, pw, frame].Real;
        double p2 = data[i1 + 1, ch, pw, frame].Real;
        double p3 = data[i1 + 2, ch, pw, frame].Real;
        
        double t2 = t * t;
        double t3 = t2 * t;
        
        return 0.5 * (
            (2 * p1) +
            (-p0 + p2) * t +
            (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 +
            (-p0 + 3 * p1 - 3 * p2 + p3) * t3
        );
    }
    
    /// <summary>
    /// Apply log compression to envelope data
    /// </summary>
    public double[,] ApplyLogCompression(double[,] envelope, double dynamicRange)
    {
        int rows = envelope.GetLength(0);
        int cols = envelope.GetLength(1);
        
        double maxVal = 0;
        for (int i = 0; i < rows; i++)
        for (int j = 0; j < cols; j++)
            maxVal = Math.Max(maxVal, envelope[i, j]);
        
        if (maxVal <= 0) maxVal = 1;
        
        var compressed = new double[rows, cols];
        double epsilon = maxVal * 1e-6;
        
        Parallel.For(0, rows, i =>
        {
            for (int j = 0; j < cols; j++)
            {
                double dB = 20 * Math.Log10((envelope[i, j] + epsilon) / maxVal);
                dB = Math.Max(dB, -dynamicRange);
                compressed[i, j] = (dB + dynamicRange) / dynamicRange;
            }
        });
        
        return compressed;
    }
    
    /// <summary>
    /// Compute apodization weight
    /// </summary>
    private double ComputeApodization(double distance, double aperture, ApodizationType type)
    {
        if (aperture <= 0) return 1.0;
        
        double normalized = distance / aperture;
        if (normalized > 1) return 0.0;
        
        return type switch
        {
            ApodizationType.None => 1.0,
            ApodizationType.Hanning => 0.5 * (1 + Math.Cos(Math.PI * normalized)),
            ApodizationType.Hamming => 0.54 + 0.46 * Math.Cos(Math.PI * normalized),
            ApodizationType.Blackman => 0.42 - 0.5 * Math.Cos(Math.PI * (1 - normalized)) + 0.08 * Math.Cos(2 * Math.PI * (1 - normalized)),
            ApodizationType.Tukey25 => normalized < 0.75 ? 1.0 : 0.5 * (1 + Math.Cos(4 * Math.PI * (normalized - 0.75))),
            ApodizationType.Tukey50 => normalized < 0.5 ? 1.0 : 0.5 * (1 + Math.Cos(2 * Math.PI * (normalized - 0.5))),
            _ => 1.0
        };
    }
    
    /// <summary>
    /// Compute 2D envelope using Hilbert transform per column
    /// </summary>
    private double[,] ComputeEnvelope2D(double[,] rfData)
    {
        int rows = rfData.GetLength(0);
        int cols = rfData.GetLength(1);
        
        var envelope = new double[rows, cols];
        
        // Apply Hilbert transform per column (along depth) in parallel
        Parallel.For(0, cols, x =>
        {
            // Pad to next power of 2 for efficient FFT
            int nfft = NextPowerOf2(rows);
            var column = new Complex[nfft];
            
            for (int z = 0; z < rows; z++)
                column[z] = new Complex(rfData[z, x], 0);
            
            // Hilbert transform via FFT
            Fourier.Forward(column, FourierOptions.Default);
            
            // Zero negative frequencies, double positive frequencies
            column[0] = column[0];  // DC unchanged
            for (int i = 1; i < nfft / 2; i++)
                column[i] *= 2;
            // Nyquist
            if (nfft % 2 == 0)
                column[nfft / 2] = column[nfft / 2];
            // Zero negative frequencies
            for (int i = nfft / 2 + 1; i < nfft; i++)
                column[i] = Complex.Zero;
            
            Fourier.Inverse(column, FourierOptions.Default);
            
            // Extract envelope (magnitude of analytic signal)
            for (int z = 0; z < rows; z++)
                envelope[z, x] = column[z].Magnitude;
        });
        
        return envelope;
    }
    
    private int NextPowerOf2(int n)
    {
        int p = 1;
        while (p < n) p *= 2;
        return p;
    }
    
    /// <summary>
    /// Convert B-mode data to grayscale bitmap
    /// </summary>
    public SKBitmap CreateBModeImage(double[,] bmode, int targetWidth = 0, int targetHeight = 0)
    {
        int rows = bmode.GetLength(0);
        int cols = bmode.GetLength(1);
        
        if (targetWidth <= 0) targetWidth = cols;
        if (targetHeight <= 0) targetHeight = rows;
        
        var bitmap = new SKBitmap(targetWidth, targetHeight, SKColorType.Rgba8888, SKAlphaType.Opaque);
        
        for (int y = 0; y < targetHeight; y++)
        {
            int srcY = y * rows / targetHeight;
            for (int x = 0; x < targetWidth; x++)
            {
                int srcX = x * cols / targetWidth;
                byte gray = (byte)(Math.Clamp(bmode[srcY, srcX], 0, 1) * 255);
                bitmap.SetPixel(x, y, new SKColor(gray, gray, gray));
            }
        }
        
        return bitmap;
    }
    
    /// <summary>
    /// Create colored B-mode visualization
    /// </summary>
    public SKBitmap CreateColoredBModeImage(double[,] bmode, ColorMap colorMap = ColorMap.Grayscale)
    {
        int rows = bmode.GetLength(0);
        int cols = bmode.GetLength(1);
        
        var bitmap = new SKBitmap(cols, rows, SKColorType.Rgba8888, SKAlphaType.Opaque);
        
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < cols; x++)
            {
                double val = Math.Clamp(bmode[y, x], 0, 1);
                var color = GetColorMapValue(val, colorMap);
                bitmap.SetPixel(x, y, color);
            }
        }
        
        return bitmap;
    }
    
    private SKColor GetColorMapValue(double value, ColorMap colorMap)
    {
        value = Math.Clamp(value, 0, 1);
        
        return colorMap switch
        {
            ColorMap.Hot => GetHotColor(value),
            ColorMap.Jet => GetJetColor(value),
            ColorMap.Viridis => GetViridisColor(value),
            ColorMap.Bone => GetBoneColor(value),
            _ => new SKColor((byte)(value * 255), (byte)(value * 255), (byte)(value * 255))
        };
    }
    
    private SKColor GetHotColor(double v)
    {
        byte r = (byte)(Math.Clamp(v * 3, 0, 1) * 255);
        byte g = (byte)(Math.Clamp(v * 3 - 1, 0, 1) * 255);
        byte b = (byte)(Math.Clamp(v * 3 - 2, 0, 1) * 255);
        return new SKColor(r, g, b);
    }
    
    private SKColor GetJetColor(double v)
    {
        double r = Math.Clamp(1.5 - Math.Abs(4 * v - 3), 0, 1);
        double g = Math.Clamp(1.5 - Math.Abs(4 * v - 2), 0, 1);
        double b = Math.Clamp(1.5 - Math.Abs(4 * v - 1), 0, 1);
        return new SKColor((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
    }
    
    private SKColor GetViridisColor(double v)
    {
        double r = 0.267 + 0.329 * v + 0.404 * v * v;
        double g = 0.004 + 0.873 * v - 0.367 * v * v;
        double b = 0.329 + 0.548 * v - 0.569 * v * v;
        return new SKColor(
            (byte)(Math.Clamp(r, 0, 1) * 255),
            (byte)(Math.Clamp(g, 0, 1) * 255),
            (byte)(Math.Clamp(b, 0, 1) * 255));
    }
    
    private SKColor GetBoneColor(double v)
    {
        double r = v * 0.85;
        double g = v;
        double b = Math.Min(v * 1.15, 1);
        return new SKColor(
            (byte)(Math.Clamp(r, 0, 1) * 255),
            (byte)(Math.Clamp(g, 0, 1) * 255),
            (byte)(Math.Clamp(b, 0, 1) * 255));
    }
}

public enum ColorMap
{
    Grayscale,
    Hot,
    Jet,
    Viridis,
    Bone
}
