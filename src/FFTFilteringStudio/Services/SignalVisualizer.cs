using System.Numerics;
using SkiaSharp;
using UltrasoundFFTStudio.Models;

namespace UltrasoundFFTStudio.Services;

/// <summary>
/// Creates visualizations for ultrasound signals and spectra
/// </summary>
public class SignalVisualizer
{
    private const int DefaultWidth = 800;
    private const int DefaultHeight = 250;
    
    // Color scheme
    private static readonly SKColor BackgroundColor = new(18, 22, 32);
    private static readonly SKColor GridColor = new(45, 55, 72);
    private static readonly SKColor TextColor = new(200, 200, 200);
    private static readonly SKColor AxisColor = new(120, 140, 160);
    
    // Signal colors for different stages
    private static readonly Dictionary<ProcessingStage, SKColor> StageColors = new()
    {
        { ProcessingStage.RawRF, new SKColor(66, 165, 245) },      // Blue
        { ProcessingStage.IQDemodulated, new SKColor(171, 71, 188) }, // Purple
        { ProcessingStage.LowPassFiltered, new SKColor(255, 167, 38) }, // Orange
        { ProcessingStage.Envelope, new SKColor(102, 187, 106) },    // Green
        { ProcessingStage.LogCompressed, new SKColor(239, 83, 80) }, // Red
    };
    
    /// <summary>
    /// Create waveform visualization for a processing stage
    /// </summary>
    public SKBitmap CreateWaveformImage(ProcessingStageResult result, int width = DefaultWidth, int height = DefaultHeight)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        
        canvas.Clear(BackgroundColor);
        
        var signal = result.GetReal();
        if (signal.Length == 0) return bitmap;
        
        // Margins
        int marginLeft = 70, marginRight = 20, marginTop = 35, marginBottom = 40;
        int plotWidth = width - marginLeft - marginRight;
        int plotHeight = height - marginTop - marginBottom;
        
        // Find signal range
        double minVal = signal.Min();
        double maxVal = signal.Max();
        double range = maxVal - minVal;
        if (range < 1e-10) range = 1;
        
        // Draw grid
        DrawGrid(canvas, marginLeft, marginTop, plotWidth, plotHeight, minVal, maxVal);
        
        // Draw signal
        var signalColor = StageColors.GetValueOrDefault(result.Stage, new SKColor(100, 200, 255));
        using var signalPaint = new SKPaint
        {
            Color = signalColor,
            StrokeWidth = 1.5f,
            IsAntialias = true,
            Style = SKPaintStyle.Stroke
        };
        
        var path = new SKPath();
        int step = Math.Max(1, signal.Length / plotWidth);
        
        for (int i = 0; i < signal.Length; i += step)
        {
            float x = marginLeft + (float)i / signal.Length * plotWidth;
            float y = marginTop + (float)((maxVal - signal[i]) / range * plotHeight);
            
            if (i == 0)
                path.MoveTo(x, y);
            else
                path.LineTo(x, y);
        }
        
        canvas.DrawPath(path, signalPaint);
        
        // Draw title
        string title = GetStageTitle(result.Stage);
        DrawTitle(canvas, title, width, signalColor);
        
        // Draw axis labels
        DrawAxisLabels(canvas, result, marginLeft, marginTop, plotWidth, plotHeight, width, height);
        
        return bitmap;
    }
    
    /// <summary>
    /// Create spectrum visualization
    /// </summary>
    public SKBitmap CreateSpectrumImage(ProcessingStageResult result, int width = DefaultWidth, int height = DefaultHeight,
        double? highlightLowCutoff = null, double? highlightHighCutoff = null)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        
        canvas.Clear(BackgroundColor);
        
        var spectrum = result.GetSpectrumMagnitudeDb();
        var freqAxis = result.FrequencyAxis;
        
        if (spectrum.Length == 0) return bitmap;
        
        // Only show positive frequencies
        int halfN = spectrum.Length / 2;
        
        int marginLeft = 70, marginRight = 20, marginTop = 35, marginBottom = 40;
        int plotWidth = width - marginLeft - marginRight;
        int plotHeight = height - marginTop - marginBottom;
        
        // Find range (dB)
        double maxDb = spectrum.Take(halfN).Max();
        double minDb = Math.Max(maxDb - 80, spectrum.Take(halfN).Min()); // 80 dB range
        double range = maxDb - minDb;
        if (range < 1e-10) range = 1;
        
        // Draw grid
        DrawGrid(canvas, marginLeft, marginTop, plotWidth, plotHeight, minDb, maxDb);
        
        // Highlight filter cutoff region
        if (highlightLowCutoff.HasValue || highlightHighCutoff.HasValue)
        {
            double maxFreq = result.SamplingRate / 2;
            
            using var highlightPaint = new SKPaint
            {
                Color = new SKColor(255, 200, 100, 40),
                Style = SKPaintStyle.Fill
            };
            
            float xLow = marginLeft;
            float xHigh = marginLeft + plotWidth;
            
            if (highlightLowCutoff.HasValue)
            {
                xLow = marginLeft + (float)(highlightLowCutoff.Value / maxFreq * plotWidth);
            }
            if (highlightHighCutoff.HasValue)
            {
                xHigh = marginLeft + (float)(highlightHighCutoff.Value / maxFreq * plotWidth);
            }
            
            canvas.DrawRect(xLow, marginTop, xHigh - xLow, plotHeight, highlightPaint);
            
            // Draw cutoff lines
            using var cutoffPaint = new SKPaint
            {
                Color = new SKColor(255, 200, 100),
                StrokeWidth = 2f,
                PathEffect = SKPathEffect.CreateDash(new float[] { 6, 4 }, 0)
            };
            
            if (highlightLowCutoff.HasValue)
                canvas.DrawLine(xLow, marginTop, xLow, marginTop + plotHeight, cutoffPaint);
            if (highlightHighCutoff.HasValue)
                canvas.DrawLine(xHigh, marginTop, xHigh, marginTop + plotHeight, cutoffPaint);
        }
        
        // Draw spectrum
        var spectrumColor = new SKColor(255, 167, 38);
        using var spectrumPaint = new SKPaint
        {
            Color = spectrumColor,
            StrokeWidth = 1.5f,
            IsAntialias = true,
            Style = SKPaintStyle.Stroke
        };
        
        var path = new SKPath();
        int step = Math.Max(1, halfN / plotWidth);
        
        for (int i = 0; i < halfN; i += step)
        {
            float x = marginLeft + (float)i / halfN * plotWidth;
            double dB = Math.Clamp(spectrum[i], minDb, maxDb);
            float y = marginTop + (float)((maxDb - dB) / range * plotHeight);
            
            if (i == 0)
                path.MoveTo(x, y);
            else
                path.LineTo(x, y);
        }
        
        canvas.DrawPath(path, spectrumPaint);
        
        // Draw title
        DrawTitle(canvas, $"Spectrum ({GetStageTitle(result.Stage)})", width, spectrumColor);
        
        // Draw frequency axis
        DrawSpectrumAxisLabels(canvas, result.SamplingRate / 2, minDb, maxDb, 
            marginLeft, marginTop, plotWidth, plotHeight, width, height);
        
        return bitmap;
    }
    
    /// <summary>
    /// Create I/Q constellation diagram
    /// </summary>
    public SKBitmap CreateIQConstellation(ProcessingStageResult result, int width = 300, int height = 300)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        
        canvas.Clear(BackgroundColor);
        
        var signal = result.Signal;
        if (signal.Length == 0) return bitmap;
        
        int margin = 40;
        int plotSize = Math.Min(width, height) - 2 * margin;
        int centerX = width / 2;
        int centerY = height / 2;
        
        // Find scale
        double maxMag = signal.Max(c => Math.Max(Math.Abs(c.Real), Math.Abs(c.Imaginary)));
        if (maxMag < 1e-10) maxMag = 1;
        
        // Draw grid
        using var gridPaint = new SKPaint { Color = GridColor, StrokeWidth = 1 };
        canvas.DrawLine(margin, centerY, width - margin, centerY, gridPaint);
        canvas.DrawLine(centerX, margin, centerX, height - margin, gridPaint);
        
        // Draw circle
        canvas.DrawCircle(centerX, centerY, plotSize / 2, gridPaint);
        
        // Draw points
        using var pointPaint = new SKPaint
        {
            Color = new SKColor(100, 200, 255, 150),
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };
        
        int step = Math.Max(1, signal.Length / 2000); // Limit points for performance
        
        for (int i = 0; i < signal.Length; i += step)
        {
            float x = centerX + (float)(signal[i].Real / maxMag * plotSize / 2);
            float y = centerY - (float)(signal[i].Imaginary / maxMag * plotSize / 2);
            canvas.DrawCircle(x, y, 1.5f, pointPaint);
        }
        
        // Draw title and labels
        using var textPaint = new SKPaint
        {
            Color = TextColor,
            TextSize = 12,
            IsAntialias = true
        };
        canvas.DrawText("I/Q Constellation", 10, 20, textPaint);
        canvas.DrawText("I", width - margin + 5, centerY + 4, textPaint);
        canvas.DrawText("Q", centerX - 4, margin - 10, textPaint);
        
        return bitmap;
    }
    
    /// <summary>
    /// Create filter response visualization
    /// </summary>
    public SKBitmap CreateFilterResponseImage(
        (double[] frequency, double[] magnitude) response,
        double cutoffFreq,
        int width = DefaultWidth, int height = DefaultHeight)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        
        canvas.Clear(BackgroundColor);
        
        if (response.frequency.Length == 0) return bitmap;
        
        int marginLeft = 70, marginRight = 20, marginTop = 35, marginBottom = 40;
        int plotWidth = width - marginLeft - marginRight;
        int plotHeight = height - marginTop - marginBottom;
        
        double maxFreq = response.frequency.Max();
        double maxMag = response.magnitude.Max();
        if (maxMag < 1e-10) maxMag = 1;
        
        // Draw grid
        DrawGrid(canvas, marginLeft, marginTop, plotWidth, plotHeight, 0, 1);
        
        // Draw -3dB line
        using var dbLinePaint = new SKPaint
        {
            Color = new SKColor(255, 100, 100, 100),
            StrokeWidth = 1,
            PathEffect = SKPathEffect.CreateDash(new float[] { 4, 4 }, 0)
        };
        float db3y = marginTop + plotHeight * (1 - 0.707f);
        canvas.DrawLine(marginLeft, db3y, marginLeft + plotWidth, db3y, dbLinePaint);
        
        // Draw cutoff line
        float cutoffX = marginLeft + (float)(cutoffFreq / maxFreq * plotWidth);
        using var cutoffPaint = new SKPaint
        {
            Color = new SKColor(255, 200, 100),
            StrokeWidth = 2
        };
        canvas.DrawLine(cutoffX, marginTop, cutoffX, marginTop + plotHeight, cutoffPaint);
        
        // Draw response curve
        using var responsePaint = new SKPaint
        {
            Color = new SKColor(100, 200, 255),
            StrokeWidth = 2,
            IsAntialias = true,
            Style = SKPaintStyle.Stroke
        };
        
        var path = new SKPath();
        for (int i = 0; i < response.frequency.Length; i++)
        {
            float x = marginLeft + (float)(response.frequency[i] / maxFreq * plotWidth);
            float y = marginTop + plotHeight * (1 - (float)(response.magnitude[i] / maxMag));
            
            if (i == 0)
                path.MoveTo(x, y);
            else
                path.LineTo(x, y);
        }
        
        canvas.DrawPath(path, responsePaint);
        
        // Title
        DrawTitle(canvas, "LPF Frequency Response", width, new SKColor(100, 200, 255));
        
        // Axis labels
        using var labelPaint = new SKPaint { Color = TextColor, TextSize = 11, IsAntialias = true };
        canvas.DrawText("Frequency (MHz)", width / 2 - 40, height - 8, labelPaint);
        canvas.DrawText($"fc={cutoffFreq / 1e6:F2} MHz", cutoffX + 5, marginTop + 20, labelPaint);
        canvas.DrawText("-3dB", marginLeft + 5, db3y - 3, labelPaint);
        
        return bitmap;
    }
    
    /// <summary>
    /// Create comparison view of two signals
    /// </summary>
    public SKBitmap CreateComparisonImage(
        ProcessingStageResult before, ProcessingStageResult after,
        int width = DefaultWidth, int height = DefaultHeight)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        
        canvas.Clear(BackgroundColor);
        
        var signalBefore = before.GetReal();
        var signalAfter = after.GetReal();
        
        if (signalBefore.Length == 0 || signalAfter.Length == 0) return bitmap;
        
        int marginLeft = 70, marginRight = 20, marginTop = 35, marginBottom = 40;
        int plotWidth = width - marginLeft - marginRight;
        int plotHeight = height - marginTop - marginBottom;
        
        // Find combined range
        double minVal = Math.Min(signalBefore.Min(), signalAfter.Min());
        double maxVal = Math.Max(signalBefore.Max(), signalAfter.Max());
        double range = maxVal - minVal;
        if (range < 1e-10) range = 1;
        
        DrawGrid(canvas, marginLeft, marginTop, plotWidth, plotHeight, minVal, maxVal);
        
        // Draw before signal (faded)
        using var beforePaint = new SKPaint
        {
            Color = StageColors.GetValueOrDefault(before.Stage, SKColors.Gray).WithAlpha(100),
            StrokeWidth = 1,
            IsAntialias = true,
            Style = SKPaintStyle.Stroke
        };
        
        var beforePath = new SKPath();
        int step = Math.Max(1, signalBefore.Length / plotWidth);
        for (int i = 0; i < signalBefore.Length; i += step)
        {
            float x = marginLeft + (float)i / signalBefore.Length * plotWidth;
            float y = marginTop + (float)((maxVal - signalBefore[i]) / range * plotHeight);
            if (i == 0) beforePath.MoveTo(x, y); else beforePath.LineTo(x, y);
        }
        canvas.DrawPath(beforePath, beforePaint);
        
        // Draw after signal
        using var afterPaint = new SKPaint
        {
            Color = StageColors.GetValueOrDefault(after.Stage, new SKColor(100, 255, 100)),
            StrokeWidth = 1.5f,
            IsAntialias = true,
            Style = SKPaintStyle.Stroke
        };
        
        var afterPath = new SKPath();
        step = Math.Max(1, signalAfter.Length / plotWidth);
        for (int i = 0; i < signalAfter.Length; i += step)
        {
            float x = marginLeft + (float)i / signalAfter.Length * plotWidth;
            float y = marginTop + (float)((maxVal - signalAfter[i]) / range * plotHeight);
            if (i == 0) afterPath.MoveTo(x, y); else afterPath.LineTo(x, y);
        }
        canvas.DrawPath(afterPath, afterPaint);
        
        // Title and legend
        DrawTitle(canvas, $"{GetStageTitle(before.Stage)} → {GetStageTitle(after.Stage)}", width, afterPaint.Color);
        
        return bitmap;
    }
    
    private void DrawGrid(SKCanvas canvas, int left, int top, int width, int height, double minVal, double maxVal)
    {
        using var gridPaint = new SKPaint
        {
            Color = GridColor,
            StrokeWidth = 1
        };
        
        // Vertical grid lines
        for (int i = 0; i <= 10; i++)
        {
            float x = left + i * width / 10f;
            canvas.DrawLine(x, top, x, top + height, gridPaint);
        }
        
        // Horizontal grid lines
        for (int i = 0; i <= 5; i++)
        {
            float y = top + i * height / 5f;
            canvas.DrawLine(left, y, left + width, y, gridPaint);
        }
        
        // Border
        using var borderPaint = new SKPaint
        {
            Color = AxisColor,
            StrokeWidth = 1,
            Style = SKPaintStyle.Stroke
        };
        canvas.DrawRect(left, top, width, height, borderPaint);
    }
    
    private void DrawTitle(SKCanvas canvas, string title, int width, SKColor color)
    {
        using var titlePaint = new SKPaint
        {
            Color = color,
            TextSize = 14,
            IsAntialias = true,
            FakeBoldText = true
        };
        canvas.DrawText(title, 10, 22, titlePaint);
    }
    
    private void DrawAxisLabels(SKCanvas canvas, ProcessingStageResult result,
        int left, int top, int width, int height, int totalWidth, int totalHeight)
    {
        using var labelPaint = new SKPaint
        {
            Color = TextColor,
            TextSize = 11,
            IsAntialias = true
        };
        
        // X-axis label (time)
        double duration = result.TimeAxis.Length > 0 
            ? (result.TimeAxis[^1] - result.TimeAxis[0]) * 1000 // ms
            : 0;
        canvas.DrawText($"Time ({duration:F2} ms)", totalWidth / 2 - 30, totalHeight - 8, labelPaint);
        
        // Y-axis label
        canvas.Save();
        canvas.RotateDegrees(-90, 15, totalHeight / 2);
        canvas.DrawText("Amplitude", 15, totalHeight / 2 + 30, labelPaint);
        canvas.Restore();
    }
    
    private void DrawSpectrumAxisLabels(SKCanvas canvas, double maxFreq, double minDb, double maxDb,
        int left, int top, int width, int height, int totalWidth, int totalHeight)
    {
        using var labelPaint = new SKPaint
        {
            Color = TextColor,
            TextSize = 11,
            IsAntialias = true
        };
        
        // X-axis (frequency)
        canvas.DrawText($"Frequency (0 - {maxFreq / 1e6:F2} MHz)", totalWidth / 2 - 60, totalHeight - 8, labelPaint);
        
        // Y-axis (dB)
        canvas.DrawText($"{maxDb:F0} dB", left - 50, top + 12, labelPaint);
        canvas.DrawText($"{minDb:F0} dB", left - 50, top + height, labelPaint);
    }
    
    private string GetStageTitle(ProcessingStage stage)
    {
        return stage switch
        {
            ProcessingStage.RawRF => "Raw RF Signal",
            ProcessingStage.IQDemodulated => "IQ Demodulated",
            ProcessingStage.LowPassFiltered => "Low-Pass Filtered",
            ProcessingStage.Envelope => "Envelope",
            ProcessingStage.LogCompressed => "Log Compressed",
            ProcessingStage.BMode => "B-Mode",
            _ => stage.ToString()
        };
    }
}

