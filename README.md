# 🔬 Ultrasound FFT Filtering Studio

**Interactive RF→IQ→B-mode Ultrasound Signal Processing Pipeline**

A comprehensive C#/.NET desktop application for visualizing and analyzing the complete ultrasound signal processing chain, from raw RF data to reconstructed B-mode images. Built with Avalonia UI for cross-platform support.

![Pipeline](docs/pipeline-diagram.png)

## 🎯 Key Features

### Signal Processing Pipeline

- **IQ Demodulation**: Hilbert transform + complex mixing with local oscillator
- **Low-Pass Filtering**: FIR filter with configurable window functions (Kaiser, Hamming, Blackman, etc.)
- **Envelope Detection**: |I + jQ| magnitude computation
- **Log Compression**: Dynamic range compression for B-mode display
- **DAS Beamforming**: Delay-And-Sum algorithm with apodization

### Interactive Visualization

- Real-time waveform display for each processing stage
- FFT spectrum analysis with frequency domain filter visualization
- I/Q constellation diagram
- B-mode image with multiple colormaps

### Quality Metrics

- SNR (Signal-to-Noise Ratio)
- CNR (Contrast-to-Noise Ratio)
- GCNR (Generalized CNR)
- ENL (Equivalent Number of Looks)

## 📊 Data Source

Uses the [PICMUS (Plane-wave Imaging Challenge)](https://www.creatis.insa-lyon.fr/Challenge/IEEE_IUS_2016/) dataset:

- **Simulation data**: Resolution/distortion and contrast/speckle phantoms
- **Experimental data**: Physical phantom measurements
- **In-vivo data**: Carotid artery (cross-section and longitudinal views)

Both RF and IQ pre-beamformed data formats are supported.

## 🏗️ Architecture

```
┌─────────────────────────────────────────────────────────────┐
│                    Ultrasound FFT Studio                    │
├─────────────────────────────────────────────────────────────┤
│  ┌─────────┐   ┌─────────┐   ┌─────────┐   ┌─────────────┐ │
│  │ HDF5    │──▶│ Signal  │──▶│ Beam    │──▶│ Quality     │ │
│  │ Loader  │   │Processor│   │ Former  │   │ Metrics     │ │
│  └─────────┘   └─────────┘   └─────────┘   └─────────────┘ │
│       │             │             │               │         │
│       └─────────────┼─────────────┼───────────────┘         │
│                     ▼                                       │
│            ┌─────────────────┐                              │
│            │  Visualizer     │                              │
│            │  (Waveforms,    │                              │
│            │   Spectra,      │                              │
│            │   B-mode)       │                              │
│            └─────────────────┘                              │
└─────────────────────────────────────────────────────────────┘
```

### Key Components

| Component                  | Description                              |
| -------------------------- | ---------------------------------------- |
| `Hdf5DataLoader`           | Loads PICMUS HDF5 datasets (RF/IQ)       |
| `UltrasoundProcessor`      | IQ demodulation, LPF, envelope detection |
| `BeamFormer`               | DAS beamforming with apodization         |
| `SignalVisualizer`         | Waveform and spectrum rendering          |
| `QualityMetricsCalculator` | SNR, CNR, GCNR, ENL computation          |

## 🚀 Getting Started

### Prerequisites

- .NET 8.0 SDK
- PICMUS dataset (included in `Assets/plane-wave/`)

### Build & Run

```bash
cd src/FFTFilteringStudio
dotnet restore
dotnet run
```

### Usage

1. **Select Dataset**: Choose a PICMUS dataset from the dropdown (RF or IQ format)
2. **Load Data**: Click "Load Dataset" to read HDF5 file
3. **Explore A-lines**: Adjust channel/firing sliders to view different signal positions
4. **Configure Pipeline**:
   - Set center frequency for IQ demodulation
   - Adjust LPF cutoff and order
   - Select window function
5. **Run Beamforming**: Choose plane wave indices and click "Run Beamforming"
6. **Analyze**: View B-mode image and quality metrics

## 🔧 Pipeline Parameters

### IQ Demodulation

- **Center Frequency (f₀)**: 1-15 MHz
- **Downsample Factor**: 1-8x

### Low-Pass Filter

- **Cutoff Frequency**: 0.1-10 MHz
- **Filter Order**: 8-256 taps
- **Window Types**: Rectangular, Hanning, Hamming, Blackman, Kaiser

### Beamforming

- **Plane Wave Indices**: Single, 3, 11, or all angles
- **Dynamic Range**: 20-80 dB
- **F-number**: 0.5-3.0
- **Apodization**: None, Hanning, Hamming, Tukey 25%, Tukey 50%

## 📐 Mathematical Background

### IQ Demodulation

Given RF signal $r(t)$ and center frequency $f_0$:

$$s_{analytic}(t) = r(t) + j \cdot \mathcal{H}\{r(t)\}$$

$$IQ(t) = s_{analytic}(t) \cdot e^{-j2\pi f_0 t}$$

### Envelope Detection

$$envelope(t) = |I(t) + jQ(t)| = \sqrt{I(t)^2 + Q(t)^2}$$

### Log Compression

$$B(t) = 20 \cdot \log_{10}\left(\frac{envelope(t)}{max(envelope)} + \epsilon\right)$$

Clipped to dynamic range $[-DR, 0]$ dB.

### DAS Beamforming

For pixel at $(x, z)$ with plane wave angle $\theta$:

$$\tau_{tx} = \frac{z \cos\theta + x \sin\theta}{c_0}$$

$$\tau_{rx,n} = \frac{\sqrt{(x_n - x)^2 + z^2}}{c_0}$$

$$p(x,z) = \sum_{n=1}^{N} w_n \cdot s_n(\tau_{tx} + \tau_{rx,n})$$

## 🎨 Screenshots

| RF Signal Analysis          | B-mode Reconstruction    |
| --------------------------- | ------------------------ |
| ![RF](docs/rf-analysis.png) | ![Bmode](docs/bmode.png) |

## 📚 References

1. Rodriguez-Molares, A., et al. "PICMUS: An open-access experimental dataset for ultrasound imaging." IEEE IUS 2016.
2. Jensen, J.A. "Field: A program for simulating ultrasound systems." Medical & Biological Engineering & Computing.
3. Treeby, B.E., & Cox, B.T. "k-Wave: MATLAB toolbox for the simulation and reconstruction of photoacoustic wave fields."

## 📄 License

This project is licensed under LGPL-3.0 - see the [LICENSE](LICENSE) file for details.

## 🙏 Acknowledgments

- PICMUS challenge organizers (CREATIS, Lyon)
- MathNet.Numerics for FFT implementation
- HDF5-CSharp for HDF5 file access
- Avalonia UI framework
