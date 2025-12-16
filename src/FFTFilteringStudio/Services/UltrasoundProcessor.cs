using System.Numerics;
using MathNet.Numerics;
using MathNet.Numerics.IntegralTransforms;
using UltrasoundFFTStudio.Models;

namespace UltrasoundFFTStudio.Services;

/// <summary>
/// Main ultrasound signal processing pipeline
/// RF → IQ Demodulation → LPF → Envelope → Log Compression
/// </summary>
public class UltrasoundProcessor
{
    private readonly Dictionary<ProcessingStage, ProcessingStageResult> _stageResults = new();
    
    public UltrasoundDataset? CurrentDataset { get; private set; }
    public PipelineSettings Settings { get; set; } = new();
    
    public event Action<ProcessingStage, double>? ProcessingProgress;
    
    /// <summary>
    /// Load and initialize processor with dataset
    /// </summary>
    public void LoadDataset(UltrasoundDataset dataset)
    {
        CurrentDataset = dataset;
        _stageResults.Clear();
        
        // Auto-detect center frequency from modulation frequency
        if (dataset.IsIQ && dataset.ModulationFrequency > 0)
        {
            Settings.CenterFrequency = dataset.ModulationFrequency;
        }
    }
    
    /// <summary>
    /// Process single A-line through the full pipeline
    /// </summary>
    public Dictionary<ProcessingStage, ProcessingStageResult> ProcessALine(
        int channelIndex, int firingIndex, int frameIndex = 0)
    {
        if (CurrentDataset == null)
            throw new InvalidOperationException("No dataset loaded");
        
        _stageResults.Clear();
        
        // Stage 1: Raw RF
        var rfSignal = CurrentDataset.GetALine(channelIndex, firingIndex, frameIndex);
        var timeVector = CurrentDataset.GetTimeVector();
        double fs = CurrentDataset.SamplingFrequency;
        
        var rfResult = CreateStageResult(ProcessingStage.RawRF, rfSignal, timeVector, fs);
        _stageResults[ProcessingStage.RawRF] = rfResult;
        ProcessingProgress?.Invoke(ProcessingStage.RawRF, 0.2);
        
        Complex[] currentSignal;
        double currentFs;
        double[] currentTime;
        
        // Stage 2: IQ Demodulation (if RF data)
        if (CurrentDataset.IsRF)
        {
            var (iqSignal, iqTime, iqFs) = Demodulate(rfSignal, timeVector, fs, 
                Settings.CenterFrequency, Settings.DownsampleFactor);
            
            var iqResult = CreateStageResult(ProcessingStage.IQDemodulated, iqSignal, iqTime, iqFs);
            _stageResults[ProcessingStage.IQDemodulated] = iqResult;
            
            currentSignal = iqSignal;
            currentTime = iqTime;
            currentFs = iqFs;
        }
        else
        {
            // Already IQ data
            currentSignal = rfSignal;
            currentTime = timeVector;
            currentFs = fs;
            
            var iqResult = CreateStageResult(ProcessingStage.IQDemodulated, currentSignal, currentTime, currentFs);
            _stageResults[ProcessingStage.IQDemodulated] = iqResult;
        }
        ProcessingProgress?.Invoke(ProcessingStage.IQDemodulated, 0.4);
        
        // Stage 3: Low-pass filtering
        var filteredSignal = ApplyLowPassFilter(currentSignal, currentFs, 
            Settings.LPFCutoffFrequency, Settings.LPFOrder, Settings.LPFWindowType);
        
        var lpfResult = CreateStageResult(ProcessingStage.LowPassFiltered, filteredSignal, currentTime, currentFs);
        _stageResults[ProcessingStage.LowPassFiltered] = lpfResult;
        ProcessingProgress?.Invoke(ProcessingStage.LowPassFiltered, 0.6);
        
        // Stage 4: Envelope detection
        var envelope = ComputeEnvelope(filteredSignal);
        
        var envResult = CreateStageResult(ProcessingStage.Envelope, 
            envelope.Select(e => new Complex(e, 0)).ToArray(), currentTime, currentFs);
        _stageResults[ProcessingStage.Envelope] = envResult;
        ProcessingProgress?.Invoke(ProcessingStage.Envelope, 0.8);
        
        // Stage 5: Log compression
        var logCompressed = ApplyLogCompression(envelope, Settings.DynamicRange);
        
        var logResult = CreateStageResult(ProcessingStage.LogCompressed,
            logCompressed.Select(v => new Complex(v, 0)).ToArray(), currentTime, currentFs);
        _stageResults[ProcessingStage.LogCompressed] = logResult;
        ProcessingProgress?.Invoke(ProcessingStage.LogCompressed, 1.0);
        
        return _stageResults;
    }
    
    /// <summary>
    /// IQ Demodulation: Hilbert transform + mixing with local oscillator
    /// </summary>
    public (Complex[] signal, double[] time, double samplingRate) Demodulate(
        Complex[] rfSignal, double[] timeVector, double fs, double centerFreq, int downsampleFactor)
    {
        int n = rfSignal.Length;
        
        // Step 1: Hilbert transform to get analytic signal
        var analyticSignal = HilbertTransform(rfSignal.Select(c => c.Real).ToArray());
        
        // Step 2: Mix with complex local oscillator
        var demodulated = new Complex[n];
        for (int i = 0; i < n; i++)
        {
            double t = timeVector[i];
            var lo = Complex.Exp(new Complex(0, -2 * Math.PI * centerFreq * t));
            demodulated[i] = analyticSignal[i] * lo;
        }
        
        // Step 3: Downsample
        int newLength = (n + downsampleFactor - 1) / downsampleFactor;
        var decimated = new Complex[newLength];
        var decimatedTime = new double[newLength];
        
        for (int i = 0; i < newLength; i++)
        {
            int srcIdx = i * downsampleFactor;
            if (srcIdx < n)
            {
                decimated[i] = demodulated[srcIdx];
                decimatedTime[i] = timeVector[srcIdx];
            }
        }
        
        return (decimated, decimatedTime, fs / downsampleFactor);
    }
    
    /// <summary>
    /// Hilbert transform to compute analytic signal
    /// </summary>
    private Complex[] HilbertTransform(double[] signal)
    {
        int n = signal.Length;
        
        // FFT of input signal
        var spectrum = new Complex[n];
        for (int i = 0; i < n; i++)
        {
            spectrum[i] = new Complex(signal[i], 0);
        }
        
        Fourier.Forward(spectrum, FourierOptions.Default);
        
        // Create single-sided spectrum (analytic signal)
        // H(f) = 2 for f > 0, 1 for f = 0, 0 for f < 0
        int halfN = n / 2;
        
        spectrum[0] *= 1;
        for (int i = 1; i < halfN; i++)
        {
            spectrum[i] *= 2;
        }
        if (n % 2 == 0)
        {
            spectrum[halfN] *= 1;
        }
        for (int i = halfN + 1; i < n; i++)
        {
            spectrum[i] = Complex.Zero;
        }
        
        // Inverse FFT
        Fourier.Inverse(spectrum, FourierOptions.Default);
        
        return spectrum;
    }
    
    /// <summary>
    /// Apply FIR low-pass filter using windowed sinc method
    /// </summary>
    public Complex[] ApplyLowPassFilter(Complex[] signal, double fs, 
        double cutoffFreq, int filterOrder, FilterWindowType windowType)
    {
        int n = signal.Length;
        int filterLength = filterOrder | 1; // Ensure odd
        int halfOrder = filterLength / 2;
        
        // Normalized cutoff frequency
        double fc = cutoffFreq / fs;
        
        // Design FIR filter coefficients using windowed sinc
        var h = new double[filterLength];
        var window = GetWindow(filterLength, windowType);
        
        for (int i = 0; i < filterLength; i++)
        {
            int m = i - halfOrder;
            if (m == 0)
            {
                h[i] = 2 * fc;
            }
            else
            {
                h[i] = Math.Sin(2 * Math.PI * fc * m) / (Math.PI * m);
            }
            h[i] *= window[i];
        }
        
        // Normalize filter
        double sum = h.Sum();
        for (int i = 0; i < filterLength; i++)
        {
            h[i] /= sum;
        }
        
        // Apply filter (convolution)
        var filtered = new Complex[n];
        
        for (int i = 0; i < n; i++)
        {
            Complex acc = Complex.Zero;
            for (int j = 0; j < filterLength; j++)
            {
                int idx = i - halfOrder + j;
                if (idx >= 0 && idx < n)
                {
                    acc += signal[idx] * h[j];
                }
            }
            filtered[i] = acc;
        }
        
        return filtered;
    }
    
    /// <summary>
    /// Frequency domain filtering (for interactive demonstration)
    /// </summary>
    public Complex[] ApplyFrequencyDomainFilter(Complex[] signal, double fs,
        double lowCutoff, double highCutoff, bool isBandPass = true)
    {
        int n = signal.Length;
        var spectrum = new Complex[n];
        Array.Copy(signal, spectrum, n);
        
        // Forward FFT
        Fourier.Forward(spectrum, FourierOptions.Default);
        
        // Create frequency mask
        double df = fs / n;
        for (int i = 0; i < n; i++)
        {
            double freq = i < n / 2 ? i * df : (i - n) * df;
            freq = Math.Abs(freq);
            
            double mask;
            if (isBandPass)
            {
                // Band-pass: pass frequencies between low and high
                mask = (freq >= lowCutoff && freq <= highCutoff) ? 1.0 : 0.0;
            }
            else
            {
                // Band-stop: reject frequencies between low and high
                mask = (freq >= lowCutoff && freq <= highCutoff) ? 0.0 : 1.0;
            }
            
            spectrum[i] *= mask;
        }
        
        // Inverse FFT
        Fourier.Inverse(spectrum, FourierOptions.Default);
        
        return spectrum;
    }
    
    /// <summary>
    /// Compute envelope using |I + jQ| = sqrt(I² + Q²)
    /// </summary>
    public double[] ComputeEnvelope(Complex[] iqSignal)
    {
        return iqSignal.Select(c => c.Magnitude).ToArray();
    }
    
    /// <summary>
    /// Log compression for B-mode display
    /// B(t) = 20 * log10(envelope + ε), clipped to dynamic range
    /// </summary>
    public double[] ApplyLogCompression(double[] envelope, double dynamicRange)
    {
        double epsilon = 1e-10;
        double maxVal = envelope.Max();
        
        var compressed = new double[envelope.Length];
        
        for (int i = 0; i < envelope.Length; i++)
        {
            double dB = 20 * Math.Log10((envelope[i] + epsilon) / (maxVal + epsilon));
            // Clip to dynamic range [−dynamicRange, 0] dB
            dB = Math.Max(dB, -dynamicRange);
            // Normalize to [0, 1]
            compressed[i] = (dB + dynamicRange) / dynamicRange;
        }
        
        return compressed;
    }
    
    /// <summary>
    /// Get window function coefficients
    /// </summary>
    private double[] GetWindow(int length, FilterWindowType type)
    {
        var window = new double[length];
        
        switch (type)
        {
            case FilterWindowType.Rectangular:
                for (int i = 0; i < length; i++) window[i] = 1.0;
                break;
                
            case FilterWindowType.Hanning:
                for (int i = 0; i < length; i++)
                    window[i] = 0.5 * (1 - Math.Cos(2 * Math.PI * i / (length - 1)));
                break;
                
            case FilterWindowType.Hamming:
                for (int i = 0; i < length; i++)
                    window[i] = 0.54 - 0.46 * Math.Cos(2 * Math.PI * i / (length - 1));
                break;
                
            case FilterWindowType.Blackman:
                for (int i = 0; i < length; i++)
                {
                    double a0 = 0.42, a1 = 0.5, a2 = 0.08;
                    window[i] = a0 - a1 * Math.Cos(2 * Math.PI * i / (length - 1)) 
                                   + a2 * Math.Cos(4 * Math.PI * i / (length - 1));
                }
                break;
                
            case FilterWindowType.Kaiser:
            default:
                double beta = 5.0; // Kaiser window parameter
                double i0Beta = Bessel.I0(beta);
                for (int i = 0; i < length; i++)
                {
                    double x = 2.0 * i / (length - 1) - 1.0;
                    window[i] = Bessel.I0(beta * Math.Sqrt(1 - x * x)) / i0Beta;
                }
                break;
        }
        
        return window;
    }
    
    /// <summary>
    /// Compute FFT spectrum of signal
    /// </summary>
    private Complex[] ComputeSpectrum(Complex[] signal)
    {
        var spectrum = new Complex[signal.Length];
        Array.Copy(signal, spectrum, signal.Length);
        Fourier.Forward(spectrum, FourierOptions.Default);
        return spectrum;
    }
    
    /// <summary>
    /// Create processing stage result with computed spectrum
    /// </summary>
    private ProcessingStageResult CreateStageResult(ProcessingStage stage, 
        Complex[] signal, double[] time, double fs)
    {
        var spectrum = ComputeSpectrum(signal);
        
        // Create frequency axis
        int n = signal.Length;
        var freqAxis = new double[n];
        double df = fs / n;
        for (int i = 0; i < n; i++)
        {
            freqAxis[i] = i < n / 2 ? i * df : (i - n) * df;
        }
        
        return new ProcessingStageResult
        {
            Stage = stage,
            Signal = signal,
            Spectrum = spectrum,
            TimeAxis = time,
            FrequencyAxis = freqAxis,
            SamplingRate = fs
        };
    }
    
    /// <summary>
    /// Get filter frequency response
    /// </summary>
    public (double[] frequency, double[] magnitude) GetFilterResponse(
        double fs, double cutoffFreq, int filterOrder, FilterWindowType windowType)
    {
        int nPoints = 512;
        var freqResponse = new double[nPoints];
        var freqAxis = new double[nPoints];
        
        double fc = cutoffFreq / fs;
        
        // Compute filter coefficients
        int filterLength = filterOrder | 1;
        int halfOrder = filterLength / 2;
        var h = new double[filterLength];
        var window = GetWindow(filterLength, windowType);
        
        for (int i = 0; i < filterLength; i++)
        {
            int m = i - halfOrder;
            if (m == 0)
            {
                h[i] = 2 * fc;
            }
            else
            {
                h[i] = Math.Sin(2 * Math.PI * fc * m) / (Math.PI * m);
            }
            h[i] *= window[i];
        }
        
        // Zero-pad and compute FFT
        var hPadded = new Complex[nPoints];
        for (int i = 0; i < filterLength && i < nPoints; i++)
        {
            hPadded[i] = new Complex(h[i], 0);
        }
        
        Fourier.Forward(hPadded, FourierOptions.Default);
        
        for (int i = 0; i < nPoints; i++)
        {
            freqAxis[i] = i * fs / nPoints;
            freqResponse[i] = hPadded[i].Magnitude;
        }
        
        // Only return first half (positive frequencies)
        var halfFreq = freqAxis.Take(nPoints / 2).ToArray();
        var halfMag = freqResponse.Take(nPoints / 2).ToArray();
        
        return (halfFreq, halfMag);
    }
    
    public ProcessingStageResult? GetStageResult(ProcessingStage stage)
    {
        return _stageResults.TryGetValue(stage, out var result) ? result : null;
    }
}

/// <summary>
/// Simple Bessel function approximation for Kaiser window
/// </summary>
internal static class Bessel
{
    public static double I0(double x)
    {
        double sum = 1.0;
        double term = 1.0;
        double x2 = x * x / 4.0;
        
        for (int k = 1; k <= 25; k++)
        {
            term *= x2 / (k * k);
            sum += term;
            if (Math.Abs(term) < 1e-12 * Math.Abs(sum))
                break;
        }
        
        return sum;
    }
}

