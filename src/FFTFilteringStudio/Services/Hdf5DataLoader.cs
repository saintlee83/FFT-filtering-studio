using System.Numerics;
using HDF5.NET;
using UltrasoundFFTStudio.Models;

namespace UltrasoundFFTStudio.Services;

/// <summary>
/// Loads PICMUS ultrasound datasets from HDF5 files
/// Supports both RF and IQ data formats
/// </summary>
public class Hdf5DataLoader
{
    /// <summary>
    /// Available PICMUS datasets
    /// </summary>
    public static readonly DatasetInfo[] AvailableDatasets = new[]
    {
        // Simulation - Resolution & Distortion
        new DatasetInfo("Resolution (Sim, RF)", "archive_to_download/database/simulation/resolution_distorsion/resolution_distorsion_simu_dataset_rf.hdf5", DatasetType.Simulation, "RF"),
        new DatasetInfo("Resolution (Sim, IQ)", "archive_to_download/database/simulation/resolution_distorsion/resolution_distorsion_simu_dataset_iq.hdf5", DatasetType.Simulation, "IQ"),
        
        // Simulation - Contrast & Speckle
        new DatasetInfo("Contrast (Sim, RF)", "archive_to_download/database/simulation/contrast_speckle/contrast_speckle_simu_dataset_rf.hdf5", DatasetType.Simulation, "RF"),
        new DatasetInfo("Contrast (Sim, IQ)", "archive_to_download/database/simulation/contrast_speckle/contrast_speckle_simu_dataset_iq.hdf5", DatasetType.Simulation, "IQ"),
        
        // Experiments - Resolution & Distortion
        new DatasetInfo("Resolution (Exp, RF)", "archive_to_download/database/experiments/resolution_distorsion/resolution_distorsion_expe_dataset_rf.hdf5", DatasetType.Experiment, "RF"),
        new DatasetInfo("Resolution (Exp, IQ)", "archive_to_download/database/experiments/resolution_distorsion/resolution_distorsion_expe_dataset_iq.hdf5", DatasetType.Experiment, "IQ"),
        
        // Experiments - Contrast & Speckle
        new DatasetInfo("Contrast (Exp, RF)", "archive_to_download/database/experiments/contrast_speckle/contrast_speckle_expe_dataset_rf.hdf5", DatasetType.Experiment, "RF"),
        new DatasetInfo("Contrast (Exp, IQ)", "archive_to_download/database/experiments/contrast_speckle/contrast_speckle_expe_dataset_iq.hdf5", DatasetType.Experiment, "IQ"),
        
        // In-vivo
        new DatasetInfo("Carotid Cross (RF)", "in_vivo/carotid_cross/carotid_cross_expe_dataset_rf.hdf5", DatasetType.InVivo, "RF"),
        new DatasetInfo("Carotid Cross (IQ)", "in_vivo/carotid_cross/carotid_cross_expe_dataset_iq.hdf5", DatasetType.InVivo, "IQ"),
        new DatasetInfo("Carotid Long (RF)", "in_vivo/carotid_long/carotid_long_expe_dataset_rf.hdf5", DatasetType.InVivo, "RF"),
        new DatasetInfo("Carotid Long (IQ)", "in_vivo/carotid_long/carotid_long_expe_dataset_iq.hdf5", DatasetType.InVivo, "IQ"),
    };
    
    private readonly string _basePath;
    
    public Hdf5DataLoader(string basePath)
    {
        _basePath = basePath;
    }
    
    /// <summary>
    /// Load ultrasound dataset from HDF5 file
    /// </summary>
    public async Task<UltrasoundDataset?> LoadDatasetAsync(string relativePath, IProgress<double>? progress = null)
    {
        string fullPath = Path.Combine(_basePath, relativePath);
        
        Console.WriteLine($"Attempting to load: {fullPath}");
        
        if (!File.Exists(fullPath))
        {
            Console.WriteLine($"File not found: {fullPath}");
            return null;
        }
        
        Console.WriteLine($"File exists, size: {new FileInfo(fullPath).Length} bytes");
        
        return await Task.Run(() => LoadDatasetInternal(fullPath, progress));
    }
    
    /// <summary>
    /// Load scan grid from HDF5 file
    /// </summary>
    public async Task<ScanGrid?> LoadScanGridAsync(string relativePath)
    {
        string fullPath = Path.Combine(_basePath, relativePath);
        
        if (!File.Exists(fullPath))
        {
            return null;
        }
        
        return await Task.Run(() => LoadScanGridInternal(fullPath));
    }
    
    private UltrasoundDataset? LoadDatasetInternal(string filePath, IProgress<double>? progress)
    {
        try
        {
            var dataset = new UltrasoundDataset();
            progress?.Report(0.1);
            
            using var h5File = H5File.OpenRead(filePath);
            Console.WriteLine($"HDF5 file opened successfully");
            
            // Find the US_DATASET group
            var usGroup = h5File.Group("US");
            if (usGroup == null)
            {
                Console.WriteLine("US group not found");
                return null;
            }
            
            Console.WriteLine("Found /US group");
            
            // Find the dataset group (usually US_DATASET0000)
            H5Group? datasetGroup = null;
            foreach (var child in usGroup.Children)
            {
                Console.WriteLine($"Found child: {child.Name}");
                if (child.Name.StartsWith("US_DATASET") && child is H5Group grp)
                {
                    datasetGroup = grp;
                    break;
                }
            }
            
            if (datasetGroup == null)
            {
                Console.WriteLine("US_DATASET group not found");
                return null;
            }
            
            Console.WriteLine($"Using dataset group: {datasetGroup.Name}");
            progress?.Report(0.2);
            
            // Read scalar values
            dataset.SoundSpeed = ReadScalar<float>(datasetGroup, "sound_speed");
            Console.WriteLine($"Sound speed: {dataset.SoundSpeed}");
            
            dataset.InitialTime = ReadScalar<float>(datasetGroup, "initial_time");
            dataset.SamplingFrequency = ReadScalar<float>(datasetGroup, "sampling_frequency");
            dataset.ModulationFrequency = ReadScalar<float>(datasetGroup, "modulation_frequency");
            dataset.PRF = ReadScalar<float>(datasetGroup, "PRF");
            
            Console.WriteLine($"Fs: {dataset.SamplingFrequency}, f0: {dataset.ModulationFrequency}");
            progress?.Report(0.3);
            
            // Read angles
            dataset.Angles = ReadArray1D<float>(datasetGroup, "angles");
            Console.WriteLine($"Angles: {dataset.Angles?.Length ?? 0} elements");
            
            progress?.Report(0.4);
            
            // Read probe geometry [channels, 3]
            dataset.ProbeGeometry = ReadArray2D<float>(datasetGroup, "probe_geometry");
            Console.WriteLine($"Probe geometry: {dataset.ProbeGeometry?.GetLength(0) ?? 0} x {dataset.ProbeGeometry?.GetLength(1) ?? 0}");
            
            progress?.Report(0.5);
            
            // Read data (complex: real + imag parts)
            var dataGroup = datasetGroup.Group("data");
            if (dataGroup == null)
            {
                Console.WriteLine("data group not found");
                return null;
            }
            
            var realData = ReadArrayMultiD(dataGroup, "real");
            var imagData = ReadArrayMultiD(dataGroup, "imag");
            
            Console.WriteLine($"Real data: {realData?.Rank ?? 0}D, Imag data: {imagData?.Rank ?? 0}D");
            
            progress?.Report(0.8);
            
            // Convert to Complex array [samples, channels, firings, frames]
            if (realData != null && imagData != null)
            {
                dataset.Data = ConvertToComplexArray(realData, imagData);
                Console.WriteLine($"Converted data: {dataset.Samples} samples, {dataset.Channels} channels, {dataset.Firings} firings");
            }
            else
            {
                Console.WriteLine("Failed to read data arrays");
                return null;
            }
            
            progress?.Report(1.0);
            
            Console.WriteLine($"✅ Loaded dataset: {dataset.Samples} samples, {dataset.Channels} channels, {dataset.Firings} firings");
            Console.WriteLine($"  Fs={dataset.SamplingFrequency/1e6:F2} MHz, f0={dataset.ModulationFrequency/1e6:F2} MHz, c={dataset.SoundSpeed} m/s");
            
            return dataset;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Error loading HDF5 file: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
            return null;
        }
    }
    
    private ScanGrid? LoadScanGridInternal(string filePath)
    {
        try
        {
            using var h5File = H5File.OpenRead(filePath);
            
            var usGroup = h5File.Group("US");
            if (usGroup == null) return null;
            
            H5Group? scanGroup = null;
            foreach (var child in usGroup.Children)
            {
                if (child.Name.StartsWith("US_SCAN") && child is H5Group grp)
                {
                    scanGroup = grp;
                    break;
                }
            }
            
            if (scanGroup == null) return null;
            
            var xAxis = ReadArray1D<double>(scanGroup, "x_axis");
            var zAxis = ReadArray1D<double>(scanGroup, "z_axis");
            
            if (xAxis == null || zAxis == null)
                return null;
            
            return new ScanGrid
            {
                XAxis = xAxis,
                ZAxis = zAxis
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error loading scan grid: {ex.Message}");
            return null;
        }
    }
    
    private T ReadScalar<T>(H5Group group, string name) where T : unmanaged
    {
        try
        {
            var dataset = group.Dataset(name);
            if (dataset == null)
            {
                Console.WriteLine($"Dataset {name} not found");
                return default;
            }
            
            var data = dataset.Read<T>();
            return data.Length > 0 ? data[0] : default;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error reading scalar {name}: {ex.Message}");
            return default;
        }
    }
    
    private T[]? ReadArray1D<T>(H5Group group, string name) where T : unmanaged
    {
        try
        {
            var dataset = group.Dataset(name);
            if (dataset == null)
            {
                Console.WriteLine($"Dataset {name} not found");
                return null;
            }
            
            return dataset.Read<T>();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error reading array1D {name}: {ex.Message}");
            return null;
        }
    }
    
    private T[,]? ReadArray2D<T>(H5Group group, string name) where T : unmanaged
    {
        try
        {
            var dataset = group.Dataset(name);
            if (dataset == null)
            {
                Console.WriteLine($"Dataset {name} not found");
                return null;
            }
            
            var dims = dataset.Space.Dimensions;
            if (dims.Length != 2)
            {
                Console.WriteLine($"Expected 2D array for {name}, got {dims.Length}D");
                return null;
            }
            
            var flatData = dataset.Read<T>();
            int rows = (int)dims[0];
            int cols = (int)dims[1];
            
            var result = new T[rows, cols];
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < cols; j++)
                {
                    result[i, j] = flatData[i * cols + j];
                }
            }
            
            return result;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error reading array2D {name}: {ex.Message}");
            return null;
        }
    }
    
    private Array? ReadArrayMultiD(H5Group group, string name)
    {
        try
        {
            var dataset = group.Dataset(name);
            if (dataset == null)
            {
                Console.WriteLine($"Dataset {name} not found");
                return null;
            }
            
            var dims = dataset.Space.Dimensions;
            Console.WriteLine($"Dataset {name} dimensions: [{string.Join(", ", dims)}]");
            
            var flatData = dataset.Read<float>();
            
            if (dims.Length == 3)
            {
                int d0 = (int)dims[0], d1 = (int)dims[1], d2 = (int)dims[2];
                var result = new float[d0, d1, d2];
                
                for (int i = 0; i < d0; i++)
                for (int j = 0; j < d1; j++)
                for (int k = 0; k < d2; k++)
                {
                    result[i, j, k] = flatData[i * d1 * d2 + j * d2 + k];
                }
                
                return result;
            }
            else if (dims.Length == 4)
            {
                int d0 = (int)dims[0], d1 = (int)dims[1], d2 = (int)dims[2], d3 = (int)dims[3];
                var result = new float[d0, d1, d2, d3];
                
                for (int i = 0; i < d0; i++)
                for (int j = 0; j < d1; j++)
                for (int k = 0; k < d2; k++)
                for (int l = 0; l < d3; l++)
                {
                    result[i, j, k, l] = flatData[i * d1 * d2 * d3 + j * d2 * d3 + k * d3 + l];
                }
                
                return result;
            }
            
            Console.WriteLine($"Unsupported dimensions: {dims.Length}");
            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error reading multiD array {name}: {ex.Message}");
            return null;
        }
    }
    
    private Complex[,,,]? ConvertToComplexArray(Array realData, Array imagData)
    {
        int[] dims = new int[realData.Rank];
        for (int i = 0; i < realData.Rank; i++)
        {
            dims[i] = realData.GetLength(i);
        }
        
        Console.WriteLine($"Raw dimensions: [{string.Join(", ", dims)}]");
        
        // HDF5 data from PICMUS is in C-order (row-major), MATLAB uses column-major
        // Original MATLAB order: [samples, channels, firings]
        // HDF5.NET reads as: [firings, channels, samples] (reversed)
        // We need to transpose to get [samples, channels, firings]
        
        int samples, channels, firings, frames;
        
        switch (realData.Rank)
        {
            case 3:
                // HDF5 returns [firings, channels, samples], we want [samples, channels, firings]
                firings = dims[0];
                channels = dims[1];
                samples = dims[2];
                frames = 1;
                break;
            case 4:
                firings = dims[0];
                channels = dims[1];
                samples = dims[2];
                frames = dims[3];
                break;
            default:
                Console.WriteLine($"Unexpected data dimensionality: {realData.Rank}");
                return null;
        }
        
        Console.WriteLine($"Interpreted as: samples={samples}, channels={channels}, firings={firings}, frames={frames}");
        
        var result = new Complex[samples, channels, firings, frames];
        
        if (realData.Rank == 3)
        {
            var real3D = (float[,,])realData;
            var imag3D = (float[,,])imagData;
            
            // Transpose: result[s,c,f,0] = raw[f,c,s]
            for (int s = 0; s < samples; s++)
            for (int c = 0; c < channels; c++)
            for (int f = 0; f < firings; f++)
            {
                result[s, c, f, 0] = new Complex(real3D[f, c, s], imag3D[f, c, s]);
            }
        }
        else
        {
            var real4D = (float[,,,])realData;
            var imag4D = (float[,,,])imagData;
            
            for (int s = 0; s < samples; s++)
            for (int c = 0; c < channels; c++)
            for (int f = 0; f < firings; f++)
            for (int fr = 0; fr < frames; fr++)
            {
                result[s, c, f, fr] = new Complex(real4D[f, c, s, fr], imag4D[f, c, s, fr]);
            }
        }
        
        return result;
    }
}

/// <summary>
/// Information about available datasets
/// </summary>
public class DatasetInfo
{
    public string Name { get; }
    public string RelativePath { get; }
    public DatasetType Type { get; }
    public string Format { get; }
    
    public DatasetInfo(string name, string relativePath, DatasetType type, string format)
    {
        Name = name;
        RelativePath = relativePath;
        Type = type;
        Format = format;
    }
    
    public string Description => $"{Type} dataset ({Format})";
}

public enum DatasetType
{
    Simulation,
    Experiment,
    InVivo
}
