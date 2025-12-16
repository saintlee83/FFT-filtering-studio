using System.Numerics;

namespace UltrasoundFFTStudio.Models;

/// <summary>
/// Represents a PICMUS ultrasound dataset loaded from HDF5 file
/// Contains RF or IQ data with metadata
/// </summary>
public class UltrasoundDataset
{
    public string Name { get; set; } = "";
    public string CreationDate { get; set; } = "";
    public string Version { get; set; } = "";
    
    /// <summary>
    /// Position of acoustic center of each element [channels, 3] (x, y, z in meters)
    /// </summary>
    public float[,]? ProbeGeometry { get; set; }
    
    /// <summary>
    /// Raw data in order [samples, channels, firings, frames]
    /// Complex for IQ, Real for RF
    /// </summary>
    public Complex[,,,]? Data { get; set; }
    
    /// <summary>
    /// Reference speed of sound (m/s), typically ~1540
    /// </summary>
    public float SoundSpeed { get; set; } = 1540f;
    
    /// <summary>
    /// Time interval between transmit event and first sample (s)
    /// </summary>
    public float InitialTime { get; set; }
    
    /// <summary>
    /// Sampling frequency (Hz)
    /// </summary>
    public float SamplingFrequency { get; set; }
    
    /// <summary>
    /// Modulation/center frequency (Hz). 0 for RF, >0 for IQ
    /// </summary>
    public float ModulationFrequency { get; set; }
    
    /// <summary>
    /// Pulse repetition frequency (Hz)
    /// </summary>
    public float PRF { get; set; } = 100f;
    
    /// <summary>
    /// Angles for plane-wave sequence (radians)
    /// </summary>
    public float[]? Angles { get; set; }
    
    // Computed properties
    public int Samples => Data?.GetLength(0) ?? 0;
    public int Channels => Data?.GetLength(1) ?? 0;
    public int Firings => Data?.GetLength(2) ?? 0;
    public int Frames => Data?.GetLength(3) ?? 0;
    
    public bool IsRF => ModulationFrequency == 0;
    public bool IsIQ => ModulationFrequency > 0;
    
    /// <summary>
    /// Get time vector for the samples
    /// </summary>
    public double[] GetTimeVector()
    {
        var time = new double[Samples];
        for (int i = 0; i < Samples; i++)
        {
            time[i] = InitialTime + i / (double)SamplingFrequency;
        }
        return time;
    }
    
    /// <summary>
    /// Get depth (z-axis) vector based on time and sound speed
    /// </summary>
    public double[] GetDepthVector()
    {
        var time = GetTimeVector();
        var depth = new double[time.Length];
        for (int i = 0; i < time.Length; i++)
        {
            depth[i] = time[i] * SoundSpeed / 2.0; // Round-trip
        }
        return depth;
    }
    
    /// <summary>
    /// Extract single A-line (single channel, single firing)
    /// </summary>
    public Complex[] GetALine(int channel, int firing, int frame = 0)
    {
        if (Data == null) return Array.Empty<Complex>();
        
        var aline = new Complex[Samples];
        for (int i = 0; i < Samples; i++)
        {
            aline[i] = Data[i, channel, firing, frame];
        }
        return aline;
    }
    
    /// <summary>
    /// Extract RF signal (real part only) for a single A-line
    /// </summary>
    public double[] GetRFLine(int channel, int firing, int frame = 0)
    {
        var aline = GetALine(channel, firing, frame);
        return aline.Select(c => c.Real).ToArray();
    }
}

/// <summary>
/// Scan grid definition for image reconstruction
/// </summary>
public class ScanGrid
{
    public double[] XAxis { get; set; } = Array.Empty<double>();
    public double[] ZAxis { get; set; } = Array.Empty<double>();
    
    public int PixelsX => XAxis.Length;
    public int PixelsZ => ZAxis.Length;
    public int TotalPixels => PixelsX * PixelsZ;
    
    /// <summary>
    /// Create default scan grid based on probe geometry
    /// </summary>
    public static ScanGrid CreateDefault(UltrasoundDataset dataset, int pixelsX = 256, int pixelsZ = 512)
    {
        if (dataset.ProbeGeometry == null) 
            return new ScanGrid();
        
        // Get probe width
        // Note: ProbeGeometry may be [3, channels] (transposed) or [channels, 3]
        double minX = double.MaxValue, maxX = double.MinValue;
        int geomRows = dataset.ProbeGeometry.GetLength(0);
        int geomCols = dataset.ProbeGeometry.GetLength(1);
        
        // Determine if transposed (columns = 3 means x,y,z; columns = channels means transposed)
        bool isTransposed = geomRows == 3 && geomCols > 3;
        int numChannels = isTransposed ? geomCols : geomRows;
        
        Console.WriteLine($"Probe geometry: {geomRows}x{geomCols}, isTransposed={isTransposed}, numChannels={numChannels}");
        
        for (int i = 0; i < numChannels; i++)
        {
            double xVal = isTransposed ? dataset.ProbeGeometry[0, i] : dataset.ProbeGeometry[i, 0];
            minX = Math.Min(minX, xVal);
            maxX = Math.Max(maxX, xVal);
        }
        
        Console.WriteLine($"Probe X range: {minX} to {maxX}");
        
        // Calculate depth range
        var depths = dataset.GetDepthVector();
        double maxDepth = depths.Length > 0 ? depths[^1] : 0.05;
        Console.WriteLine($"Max depth: {maxDepth}");
        
        var grid = new ScanGrid
        {
            XAxis = new double[pixelsX],
            ZAxis = new double[pixelsZ]
        };
        
        double margin = (maxX - minX) * 0.1;
        for (int i = 0; i < pixelsX; i++)
        {
            grid.XAxis[i] = minX - margin + (maxX - minX + 2 * margin) * i / (pixelsX - 1);
        }
        
        for (int i = 0; i < pixelsZ; i++)
        {
            grid.ZAxis[i] = maxDepth * 0.05 + maxDepth * 0.9 * i / (pixelsZ - 1);
        }
        
        return grid;
    }
}

/// <summary>
/// Processing pipeline settings
/// </summary>
public class PipelineSettings
{
    // IQ Demodulation
    public double CenterFrequency { get; set; } = 5e6; // 5 MHz default
    public int DownsampleFactor { get; set; } = 4;
    
    // LPF Settings
    public double LPFCutoffFrequency { get; set; } = 2e6; // 2 MHz
    public int LPFOrder { get; set; } = 64;
    public FilterWindowType LPFWindowType { get; set; } = FilterWindowType.Kaiser;
    
    // Log Compression
    public double DynamicRange { get; set; } = 60; // dB
    public double CompressionGamma { get; set; } = 1.0;
    
    // Beamforming
    public double ReceiveFNumber { get; set; } = 1.75;
    public ApodizationType ApodizationType { get; set; } = ApodizationType.Tukey25;
    
    // Display
    public int[] SelectedPlaneWaveIndices { get; set; } = Array.Empty<int>();
}

public enum FilterWindowType
{
    Rectangular,
    Hanning,
    Hamming,
    Blackman,
    Kaiser
}

public enum ApodizationType
{
    None,
    Hanning,
    Hamming,
    Blackman,
    Tukey25,
    Tukey50
}

/// <summary>
/// Result of each processing stage
/// </summary>
public class ProcessingStageResult
{
    public ProcessingStage Stage { get; set; }
    public double[] TimeAxis { get; set; } = Array.Empty<double>();
    public double[] FrequencyAxis { get; set; } = Array.Empty<double>();
    public Complex[] Signal { get; set; } = Array.Empty<Complex>();
    public Complex[] Spectrum { get; set; } = Array.Empty<Complex>();
    public double SamplingRate { get; set; }
    
    public double[] GetMagnitude() => Signal.Select(c => c.Magnitude).ToArray();
    public double[] GetReal() => Signal.Select(c => c.Real).ToArray();
    public double[] GetSpectrumMagnitude() => Spectrum.Select(c => c.Magnitude).ToArray();
    public double[] GetSpectrumMagnitudeDb() => Spectrum.Select(c => 20 * Math.Log10(c.Magnitude + 1e-10)).ToArray();
}

public enum ProcessingStage
{
    RawRF,
    IQDemodulated,
    LowPassFiltered,
    Envelope,
    LogCompressed,
    BMode
}

/// <summary>
/// Quality metrics for B-mode image evaluation
/// </summary>
public class QualityMetrics
{
    public double SNR { get; set; }           // Signal-to-Noise Ratio
    public double CNR { get; set; }           // Contrast-to-Noise Ratio
    public double ENL { get; set; }           // Equivalent Number of Looks (speckle)
    public double GCNR { get; set; }          // Generalized CNR
    public double Resolution { get; set; }    // Lateral/Axial resolution
    
    public override string ToString()
    {
        return $"SNR: {SNR:F2} dB | CNR: {CNR:F2} dB | ENL: {ENL:F2} | GCNR: {GCNR:F3}";
    }
}

/// <summary>
/// ROI (Region of Interest) definition for metrics calculation
/// </summary>
public class ROI
{
    public double CenterX { get; set; }
    public double CenterZ { get; set; }
    public double RadiusX { get; set; }
    public double RadiusZ { get; set; }
    public ROIType Type { get; set; }
}

public enum ROIType
{
    Signal,      // Target/lesion region
    Background   // Background/speckle region
}

