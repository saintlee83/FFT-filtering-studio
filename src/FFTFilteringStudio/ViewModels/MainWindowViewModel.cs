using System.Collections.ObjectModel;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using UltrasoundFFTStudio.Models;
using UltrasoundFFTStudio.Services;

namespace UltrasoundFFTStudio.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly Hdf5DataLoader _dataLoader;
    private readonly UltrasoundProcessor _processor;
    private readonly BeamFormer _beamFormer;
    private readonly SignalVisualizer _visualizer;
    private readonly QualityMetricsCalculator _metricsCalculator;
    
    private UltrasoundDataset? _currentDataset;
    private double[,]? _currentBModeData;
    
    // Available datasets
    public ObservableCollection<DatasetInfo> AvailableDatasets { get; } = new();
    
    [ObservableProperty]
    private DatasetInfo? _selectedDataset;
    
    // Processing state
    [ObservableProperty]
    private bool _isProcessing;
    
    [ObservableProperty]
    private bool _isDatasetLoaded;
    
    [ObservableProperty]
    private double _loadProgress;
    
    [ObservableProperty]
    private string _statusText = "Ready. Select a PICMUS dataset to begin.";
    
    // Dataset info
    [ObservableProperty]
    private string _datasetInfo = "";
    
    // Pipeline Settings
    [ObservableProperty]
    private double _centerFrequencyMHz = 5.0;
    
    [ObservableProperty]
    private int _downsampleFactor = 4;
    
    [ObservableProperty]
    private double _lpfCutoffMHz = 2.0;
    
    [ObservableProperty]
    private int _lpfOrder = 64;
    
    [ObservableProperty]
    private int _selectedWindowTypeIndex;
    
    [ObservableProperty]
    private double _dynamicRange = 60;
    
    [ObservableProperty]
    private double _receiveFNumber = 1.75;
    
    [ObservableProperty]
    private int _selectedApodizationIndex = 3; // Tukey25
    
    // Selected A-line parameters
    [ObservableProperty]
    private int _selectedChannel;
    
    [ObservableProperty]
    private int _selectedFiring;
    
    [ObservableProperty]
    private int _maxChannels = 1;
    
    [ObservableProperty]
    private int _maxFirings = 1;
    
    // Visualization images
    [ObservableProperty]
    private Bitmap? _rfWaveformImage;
    
    [ObservableProperty]
    private Bitmap? _iqWaveformImage;
    
    [ObservableProperty]
    private Bitmap? _filteredWaveformImage;
    
    [ObservableProperty]
    private Bitmap? _envelopeWaveformImage;
    
    [ObservableProperty]
    private Bitmap? _rfSpectrumImage;
    
    [ObservableProperty]
    private Bitmap? _iqSpectrumImage;
    
    [ObservableProperty]
    private Bitmap? _filteredSpectrumImage;
    
    [ObservableProperty]
    private Bitmap? _filterResponseImage;
    
    [ObservableProperty]
    private Bitmap? _bModeImage;
    
    [ObservableProperty]
    private Bitmap? _iqConstellationImage;
    
    // Quality metrics
    [ObservableProperty]
    private string _qualityMetricsText = "";
    
    [ObservableProperty]
    private string _imageStatsText = "";
    
    // Colormap selection
    public string[] ColorMaps => new[] { "Grayscale", "Hot", "Jet", "Viridis", "Bone" };
    
    [ObservableProperty]
    private int _selectedColorMapIndex;
    
    // Window types
    public string[] WindowTypes => new[] { "Rectangular", "Hanning", "Hamming", "Blackman", "Kaiser" };
    
    // Apodization types
    public string[] ApodizationTypes => new[] { "None", "Hanning", "Hamming", "Tukey 25%", "Tukey 50%" };
    
    // Beamforming progress
    [ObservableProperty]
    private double _beamformProgress;
    
    [ObservableProperty]
    private bool _isBeamforming;
    
    // Selected plane wave indices for compounding
    [ObservableProperty]
    private string _selectedPlaneWaveIndicesText = "1";
    
    public MainWindowViewModel()
    {
        // Find the Assets/plane-wave directory
        string basePath = FindDataPath();
        
        Console.WriteLine($"Data path: {basePath}");
        Console.WriteLine($"Path exists: {Directory.Exists(basePath)}");
        
        _dataLoader = new Hdf5DataLoader(basePath);
        _processor = new UltrasoundProcessor();
        _beamFormer = new BeamFormer();
        _visualizer = new SignalVisualizer();
        _metricsCalculator = new QualityMetricsCalculator();
        
        // Load available datasets
        foreach (var dataset in Hdf5DataLoader.AvailableDatasets)
        {
            AvailableDatasets.Add(dataset);
        }
        
        // Set up event handlers
        _processor.ProcessingProgress += OnProcessingProgress;
    }
    
    private void OnProcessingProgress(ProcessingStage stage, double progress)
    {
        StatusText = $"Processing: {stage} ({progress * 100:F0}%)";
    }
    
    partial void OnSelectedDatasetChanged(DatasetInfo? value)
    {
        if (value != null)
        {
            StatusText = $"Selected: {value.Name} - Click 'Load Dataset' to load";
        }
    }
    
    partial void OnSelectedChannelChanged(int value) => UpdateALineVisualization();
    partial void OnSelectedFiringChanged(int value) => UpdateALineVisualization();
    partial void OnCenterFrequencyMHzChanged(double value) => UpdatePipelineSettings();
    partial void OnDownsampleFactorChanged(int value) => UpdatePipelineSettings();
    partial void OnLpfCutoffMHzChanged(double value) => UpdatePipelineSettings();
    partial void OnLpfOrderChanged(int value) => UpdatePipelineSettings();
    partial void OnSelectedWindowTypeIndexChanged(int value) => UpdatePipelineSettings();
    partial void OnDynamicRangeChanged(double value) => UpdatePipelineSettings();
    partial void OnSelectedColorMapIndexChanged(int value) => UpdateBModeVisualization();
    
    private void UpdatePipelineSettings()
    {
        _processor.Settings = new PipelineSettings
        {
            CenterFrequency = CenterFrequencyMHz * 1e6,
            DownsampleFactor = DownsampleFactor,
            LPFCutoffFrequency = LpfCutoffMHz * 1e6,
            LPFOrder = LpfOrder,
            LPFWindowType = (FilterWindowType)SelectedWindowTypeIndex,
            DynamicRange = DynamicRange,
            ReceiveFNumber = ReceiveFNumber,
            ApodizationType = (ApodizationType)SelectedApodizationIndex
        };
        
        // Update filter response visualization
        if (IsDatasetLoaded && _currentDataset != null)
        {
            UpdateFilterResponseVisualization();
            UpdateALineVisualization();
        }
    }
    
    [RelayCommand]
    private async Task LoadDatasetAsync()
    {
        if (SelectedDataset == null)
        {
            StatusText = "Please select a dataset first.";
            return;
        }
        
        try
        {
            IsProcessing = true;
            LoadProgress = 0;
            StatusText = $"Loading {SelectedDataset.Name}...";
            
            var progress = new Progress<double>(p => LoadProgress = p * 100);
            
            _currentDataset = await _dataLoader.LoadDatasetAsync(SelectedDataset.RelativePath, progress);
            
            Console.WriteLine($">>> Dataset loaded: {_currentDataset != null}");
            
            if (_currentDataset != null)
            {
                Console.WriteLine($">>> Dataset info: {_currentDataset.Samples} samples, {_currentDataset.Channels} channels, {_currentDataset.Firings} firings");
                _processor.LoadDataset(_currentDataset);
                
                // Update UI bounds
                MaxChannels = _currentDataset.Channels - 1;
                MaxFirings = _currentDataset.Firings - 1;
                SelectedChannel = Math.Min(SelectedChannel, MaxChannels);
                SelectedFiring = MaxFirings / 2; // Start with middle firing (usually 0-degree)
                
                // Auto-detect center frequency
                if (_currentDataset.ModulationFrequency > 0)
                {
                    CenterFrequencyMHz = _currentDataset.ModulationFrequency / 1e6;
                }
                
                UpdateDatasetInfo();
                UpdatePipelineSettings();
                UpdateALineVisualization();
                
                IsDatasetLoaded = true;
                StatusText = $"✅ Loaded: {SelectedDataset.Name} " +
                    $"({_currentDataset.Samples} samples × {_currentDataset.Channels} channels × {_currentDataset.Firings} firings)";
            }
            else
            {
                StatusText = "❌ Failed to load dataset. Check file path.";
            }
        }
        catch (Exception ex)
        {
            StatusText = $"❌ Error: {ex.Message}";
            Console.WriteLine(ex.StackTrace);
        }
        finally
        {
            IsProcessing = false;
        }
    }
    
    private void UpdateDatasetInfo()
    {
        if (_currentDataset == null) return;
        
        DatasetInfo = $"Format: {(_currentDataset.IsRF ? "RF" : "IQ")}\n" +
            $"Fs: {_currentDataset.SamplingFrequency / 1e6:F2} MHz\n" +
            $"f₀: {_currentDataset.ModulationFrequency / 1e6:F2} MHz\n" +
            $"c: {_currentDataset.SoundSpeed} m/s\n" +
            $"Channels: {_currentDataset.Channels}\n" +
            $"Plane Waves: {_currentDataset.Firings}\n" +
            $"Samples: {_currentDataset.Samples}";
    }
    
    private void UpdateALineVisualization()
    {
        if (!IsDatasetLoaded || _currentDataset == null) return;
        
        try
        {
            // Process A-line through pipeline
            var stageResults = _processor.ProcessALine(SelectedChannel, SelectedFiring, 0);
            
            // Create visualizations for each stage
            if (stageResults.TryGetValue(ProcessingStage.RawRF, out var rfResult))
            {
                using var rfBitmap = _visualizer.CreateWaveformImage(rfResult);
                RfWaveformImage = ConvertToBitmap(rfBitmap);
                
                using var rfSpecBitmap = _visualizer.CreateSpectrumImage(rfResult);
                RfSpectrumImage = ConvertToBitmap(rfSpecBitmap);
            }
            
            if (stageResults.TryGetValue(ProcessingStage.IQDemodulated, out var iqResult))
            {
                using var iqBitmap = _visualizer.CreateWaveformImage(iqResult);
                IqWaveformImage = ConvertToBitmap(iqBitmap);
                
                double lpfCutoff = LpfCutoffMHz * 1e6;
                using var iqSpecBitmap = _visualizer.CreateSpectrumImage(iqResult, 
                    highlightHighCutoff: lpfCutoff);
                IqSpectrumImage = ConvertToBitmap(iqSpecBitmap);
                
                // I/Q constellation
                using var constBitmap = _visualizer.CreateIQConstellation(iqResult);
                IqConstellationImage = ConvertToBitmap(constBitmap);
            }
            
            if (stageResults.TryGetValue(ProcessingStage.LowPassFiltered, out var filteredResult))
            {
                using var filtBitmap = _visualizer.CreateWaveformImage(filteredResult);
                FilteredWaveformImage = ConvertToBitmap(filtBitmap);
                
                using var filtSpecBitmap = _visualizer.CreateSpectrumImage(filteredResult);
                FilteredSpectrumImage = ConvertToBitmap(filtSpecBitmap);
            }
            
            if (stageResults.TryGetValue(ProcessingStage.Envelope, out var envResult))
            {
                using var envBitmap = _visualizer.CreateWaveformImage(envResult);
                EnvelopeWaveformImage = ConvertToBitmap(envBitmap);
            }
        }
        catch (Exception ex)
        {
            StatusText = $"Visualization error: {ex.Message}";
        }
    }
    
    private void UpdateFilterResponseVisualization()
    {
        if (_currentDataset == null) return;
        
        try
        {
            double fs = _currentDataset.SamplingFrequency / DownsampleFactor;
            double cutoff = LpfCutoffMHz * 1e6;
            
            var response = _processor.GetFilterResponse(fs, cutoff, LpfOrder, 
                (FilterWindowType)SelectedWindowTypeIndex);
            
            using var responseBitmap = _visualizer.CreateFilterResponseImage(response, cutoff);
            FilterResponseImage = ConvertToBitmap(responseBitmap);
        }
        catch (Exception ex)
        {
            StatusText = $"Filter response error: {ex.Message}";
        }
    }
    
    [RelayCommand]
    private async Task RunBeamformingAsync()
    {
        Console.WriteLine(">>> RunBeamformingAsync called");
        
        if (_currentDataset == null)
        {
            StatusText = "Load a dataset first.";
            Console.WriteLine(">>> Dataset is null");
            return;
        }
        
        try
        {
            IsBeamforming = true;
            BeamformProgress = 0;
            StatusText = "Starting DAS beamforming...";
            Console.WriteLine(">>> Starting beamforming...");
            
            // Parse plane wave indices
            int[] pwIndices = ParsePlaneWaveIndices(SelectedPlaneWaveIndicesText, _currentDataset.Firings);
            Console.WriteLine($">>> Using {pwIndices.Length} plane waves: [{string.Join(",", pwIndices.Take(5))}...]");
            
            // Create scan grid - higher resolution for better image quality
            // Total operations: pwIndices × pixels × channels
            var scan = ScanGrid.CreateDefault(_currentDataset, 256, 512);
            Console.WriteLine($">>> Image size: {scan.PixelsX} x {scan.PixelsZ}");
            
            var settings = new PipelineSettings
            {
                ReceiveFNumber = ReceiveFNumber,
                ApodizationType = (ApodizationType)SelectedApodizationIndex,
                DynamicRange = DynamicRange
            };
            
            var progress = new Progress<double>(p =>
            {
                BeamformProgress = p * 100;
                StatusText = $"Beamforming: {p * 100:F0}%";
            });
            
            double[,] envelope;
            
            await Task.Run(() =>
            {
                if (_currentDataset.IsIQ)
                {
                    envelope = _beamFormer.BeamformIQ(_currentDataset, scan, pwIndices, settings, progress);
                }
                else
                {
                    envelope = _beamFormer.BeamformRF(_currentDataset, scan, pwIndices, settings, progress);
                }
                
                _currentBModeData = _beamFormer.ApplyLogCompression(envelope, DynamicRange);
            });
            
            UpdateBModeVisualization();
            UpdateQualityMetrics();
            
            StatusText = $"✅ Beamforming complete! {pwIndices.Length} plane wave(s) compounded.";
        }
        catch (Exception ex)
        {
            StatusText = $"❌ Beamforming error: {ex.Message}";
            Console.WriteLine($">>> Beamforming error: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
        }
        finally
        {
            IsBeamforming = false;
        }
    }
    
    private void UpdateBModeVisualization()
    {
        if (_currentBModeData == null) return;
        
        try
        {
            var colorMap = (ColorMap)SelectedColorMapIndex;
            using var bmodeBitmap = _beamFormer.CreateColoredBModeImage(_currentBModeData, colorMap);
            BModeImage = ConvertToBitmap(bmodeBitmap);
        }
        catch (Exception ex)
        {
            StatusText = $"B-mode visualization error: {ex.Message}";
        }
    }
    
    private void UpdateQualityMetrics()
    {
        if (_currentBModeData == null) return;
        
        try
        {
            var stats = _metricsCalculator.CalculateImageStatistics(_currentBModeData);
            ImageStatsText = stats.ToString();
            
            // For demo, define simple center ROIs
            int rows = _currentBModeData.GetLength(0);
            int cols = _currentBModeData.GetLength(1);
            
            var targetROI = new ROI
            {
                CenterX = 0.5,
                CenterZ = 0.5,
                RadiusX = 0.1,
                RadiusZ = 0.1,
                Type = ROIType.Signal
            };
            
            var backgroundROI = new ROI
            {
                CenterX = 0.25,
                CenterZ = 0.5,
                RadiusX = 0.1,
                RadiusZ = 0.1,
                Type = ROIType.Background
            };
            
            var metrics = _metricsCalculator.CalculateAllMetrics(_currentBModeData, targetROI, backgroundROI);
            QualityMetricsText = metrics.ToString();
        }
        catch (Exception ex)
        {
            QualityMetricsText = $"Metrics error: {ex.Message}";
        }
    }
    
    private int[] ParsePlaneWaveIndices(string text, int maxFirings)
    {
        var indices = new List<int>();
        
        // Support formats: "1", "1,3,5", "1-75", "all"
        text = text.Trim().ToLower();
        
        if (text == "all")
        {
            return Enumerable.Range(0, maxFirings).ToArray();
        }
        
        foreach (var part in text.Split(','))
        {
            var trimmed = part.Trim();
            
            if (trimmed.Contains('-'))
            {
                var range = trimmed.Split('-');
                if (range.Length == 2 && int.TryParse(range[0], out int start) && int.TryParse(range[1], out int end))
                {
                    for (int i = start - 1; i < end && i < maxFirings; i++)
                    {
                        if (i >= 0) indices.Add(i);
                    }
                }
            }
            else if (int.TryParse(trimmed, out int idx))
            {
                int zeroIdx = idx - 1;
                if (zeroIdx >= 0 && zeroIdx < maxFirings)
                    indices.Add(zeroIdx);
            }
        }
        
        return indices.Distinct().OrderBy(x => x).ToArray();
    }
    
    [RelayCommand]
    private void ApplyQuickCompound(string compoundType)
    {
        if (_currentDataset == null) return;
        
        int firings = _currentDataset.Firings;
        
        SelectedPlaneWaveIndicesText = compoundType switch
        {
            "single" => ((firings / 2) + 1).ToString(), // Middle (0-degree typically)
            "3" => string.Join(",", Enumerable.Range(0, firings).Where((_, i) => i % (firings / 3) == 0).Select(i => i + 1).Take(3)),
            "11" => string.Join(",", Enumerable.Range(0, firings).Where((_, i) => i % (firings / 11) == 0).Select(i => i + 1).Take(11)),
            "all" => "all",
            _ => SelectedPlaneWaveIndicesText
        };
    }
    
    [RelayCommand]
    private async Task SaveBModeImageAsync(object? parameter)
    {
        if (_currentBModeData == null || BModeImage == null)
        {
            StatusText = "No B-mode image to save.";
            return;
        }
        
        try
        {
            if (parameter is not Visual visual) return;
            var topLevel = TopLevel.GetTopLevel(visual);
            if (topLevel == null) return;
            
            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Save B-Mode Image",
                SuggestedFileName = "bmode_image.png",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("PNG Image") { Patterns = new[] { "*.png" } }
                }
            });
            
            if (file != null)
            {
                await using var stream = await file.OpenWriteAsync();
                BModeImage.Save(stream);
                StatusText = $"✅ B-mode image saved to {file.Name}";
            }
        }
        catch (Exception ex)
        {
            StatusText = $"Save error: {ex.Message}";
        }
    }
    
    [RelayCommand]
    private async Task SavePipelineSettingsAsync(object? parameter)
    {
        try
        {
            if (parameter is not Visual visual) return;
            var topLevel = TopLevel.GetTopLevel(visual);
            if (topLevel == null) return;
            
            var settings = new
            {
                CenterFrequencyMHz,
                DownsampleFactor,
                LpfCutoffMHz,
                LpfOrder,
                WindowType = WindowTypes[SelectedWindowTypeIndex],
                DynamicRange,
                ReceiveFNumber,
                Apodization = ApodizationTypes[SelectedApodizationIndex],
                PlaneWaveIndices = SelectedPlaneWaveIndicesText
            };
            
            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Save Pipeline Settings",
                SuggestedFileName = "pipeline_settings.json",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("JSON") { Patterns = new[] { "*.json" } }
                }
            });
            
            if (file != null)
            {
                var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                await using var stream = await file.OpenWriteAsync();
                await using var writer = new StreamWriter(stream);
                await writer.WriteAsync(json);
                StatusText = $"✅ Settings saved to {file.Name}";
            }
        }
        catch (Exception ex)
        {
            StatusText = $"Save error: {ex.Message}";
        }
    }
    
    [RelayCommand]
    private void ResetSettings()
    {
        CenterFrequencyMHz = 5.0;
        DownsampleFactor = 4;
        LpfCutoffMHz = 2.0;
        LpfOrder = 64;
        SelectedWindowTypeIndex = 4; // Kaiser
        DynamicRange = 60;
        ReceiveFNumber = 1.75;
        SelectedApodizationIndex = 3; // Tukey25
        SelectedPlaneWaveIndicesText = "1";
        
        StatusText = "Settings reset to defaults.";
    }
    
    private static Bitmap ConvertToBitmap(SKBitmap skBitmap)
    {
        using var data = skBitmap.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = new MemoryStream();
        data.SaveTo(stream);
        stream.Position = 0;
        return new Bitmap(stream);
    }
    
    /// <summary>
    /// Find the data path by searching in multiple locations
    /// </summary>
    private static string FindDataPath()
    {
        // List of possible paths to check
        var possiblePaths = new[]
        {
            // Development: relative to source directory
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Assets", "plane-wave"),
            
            // Development: current working directory
            Path.Combine(Directory.GetCurrentDirectory(), "Assets", "plane-wave"),
            
            // Published: next to executable
            Path.Combine(AppContext.BaseDirectory, "Assets", "plane-wave"),
            
            // Development: go up from bin/Debug/net8.0 to project root
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Assets", "plane-wave")),
            
            // Absolute path fallback for development
            "/Users/jaylee_83/Documents/_itsjayspace/git_clones/FFT-filtering-studio/src/FFTFilteringStudio/Assets/plane-wave",
        };
        
        foreach (var path in possiblePaths)
        {
            string fullPath = Path.GetFullPath(path);
            Console.WriteLine($"Checking path: {fullPath}");
            
            if (Directory.Exists(fullPath))
            {
                Console.WriteLine($"Found valid path: {fullPath}");
                return fullPath;
            }
        }
        
        // Return the first path as default (will show error when trying to load)
        Console.WriteLine("No valid data path found, using default");
        return possiblePaths[0];
    }
}
