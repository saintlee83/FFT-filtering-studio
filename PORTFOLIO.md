# 🔬 Ultrasound FFT Filtering Studio

> 초음파 영상 신호 처리 파이프라인 시각화 및 분석 도구

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet)
![Avalonia](https://img.shields.io/badge/Avalonia-11.2-purple?style=for-the-badge)
![HDF5](https://img.shields.io/badge/HDF5-1.0-orange?style=for-the-badge)
![License](https://img.shields.io/badge/License-LGPL--3.0-blue?style=for-the-badge)

---

## 📋 프로젝트 개요

| 항목           | 내용                                          |
| -------------- | --------------------------------------------- |
| **프로젝트명** | Ultrasound FFT Filtering Studio               |
| **유형**       | 개인 프로젝트                                 |
| **플랫폼**     | 크로스플랫폼 데스크톱 (Windows, macOS, Linux) |
| **카테고리**   | 의료영상처리 / 신호처리 / 연구도구            |

### 🎯 프로젝트 목표

**Ultrasound FFT Filtering Studio**는 초음파 영상 시스템의 신호 처리 파이프라인을 인터랙티브하게 시각화하고 분석하는 데스크톱 애플리케이션입니다. PICMUS(Plane-wave Imaging Challenge in Medical UltraSound) 데이터셋을 활용하여 실제 초음파 RF 신호에서 B-mode 영상까지의 전체 처리 과정을 단계별로 확인할 수 있습니다.

### 💡 핵심 가치

| 가치          | 설명                                             |
| ------------- | ------------------------------------------------ |
| **교육적**    | 초음파 신호 처리의 각 단계를 시각적으로 이해     |
| **연구 도구** | FFT 기반 스펙트럼 분석 및 필터 설계 검증         |
| **실용적**    | 실제 의료 영상 데이터를 활용한 파이프라인 최적화 |

---

## 🔧 기술 스택

### Core Technologies

| 분류             | 기술                  | 버전   | 역할                  |
| ---------------- | --------------------- | ------ | --------------------- |
| **Runtime**      | .NET                  | 8.0    | 크로스플랫폼 런타임   |
| **UI Framework** | Avalonia UI           | 11.2.1 | XAML 기반 데스크톱 UI |
| **수치연산**     | MathNet.Numerics      | 5.0.0  | FFT, 신호처리 연산    |
| **데이터 포맷**  | HDF5.NET              | 1.0.0  | PICMUS 데이터셋 로딩  |
| **그래픽**       | SkiaSharp             | 2.88.8 | 고성능 2D 렌더링      |
| **아키텍처**     | CommunityToolkit.MVVM | 8.3.2  | MVVM 패턴 구현        |

### 구현된 알고리즘

- **Hilbert Transform** - 해석 신호(Analytic Signal) 생성
- **IQ Demodulation** - 복소 복조 및 다운샘플링
- **FIR Low-Pass Filter** - Windowed-sinc 방식 필터 설계
- **DAS Beamforming** - Delay-And-Sum 평면파 합성
- **Log Compression** - 동적 범위 압축
- **Quality Metrics** - SNR, CNR, GCNR, ENL 계산

---

## 🏗️ 소프트웨어 아키텍처

### 계층 구조

```
┌────────────────────────────────────────────────────────────────────┐
│                        PRESENTATION LAYER                          │
│  ┌──────────────────────────────────────────────────────────────┐ │
│  │                    MainWindow.axaml                          │ │
│  │  ┌─────────────┐ ┌─────────────┐ ┌─────────────────────────┐ │ │
│  │  │ Controls    │ │ Waveforms   │ │ B-mode Display          │ │ │
│  │  │ Panel       │ │ & Spectra   │ │ & Metrics               │ │ │
│  │  └─────────────┘ └─────────────┘ └─────────────────────────┘ │ │
│  └──────────────────────────────────────────────────────────────┘ │
│                              │                                     │
│                    MainWindowViewModel                             │
│                    [ObservableProperty] [RelayCommand]             │
└────────────────────────────────────────────────────────────────────┘
                               │
┌────────────────────────────────────────────────────────────────────┐
│                         SERVICE LAYER                              │
│  ┌──────────────┐ ┌──────────────┐ ┌──────────────┐ ┌───────────┐ │
│  │ Hdf5Data     │ │ Ultrasound   │ │ Beam         │ │ Quality   │ │
│  │ Loader       │ │ Processor    │ │ Former       │ │ Metrics   │ │
│  │              │ │              │ │              │ │ Calculator│ │
│  │ • HDF5 파싱  │ │ • IQ 복조    │ │ • DAS 빔포밍 │ │ • SNR/CNR │ │
│  │ • 데이터 변환│ │ • LPF 필터   │ │ • Apodization│ │ • GCNR/ENL│ │
│  └──────────────┘ └──────────────┘ └──────────────┘ └───────────┘ │
│         │                │                │               │        │
│  ┌──────────────────────────────────────────────────────────────┐ │
│  │                    SignalVisualizer                          │ │
│  │        파형, 스펙트럼, B-mode 이미지 렌더링                  │ │
│  └──────────────────────────────────────────────────────────────┘ │
└────────────────────────────────────────────────────────────────────┘
                               │
┌────────────────────────────────────────────────────────────────────┐
│                          MODEL LAYER                               │
│  ┌────────────────┐ ┌─────────────────┐ ┌────────────────────────┐│
│  │UltrasoundDataset│ │PipelineSettings │ │ProcessingStageResult  ││
│  │• RF/IQ 데이터   │ │• 필터 파라미터  │ │• 단계별 신호/스펙트럼 ││
│  │• 프로브 지오메트리│ │• 빔포밍 설정   │ │• 시간/주파수 축       ││
│  └────────────────┘ └─────────────────┘ └────────────────────────┘│
│  ┌────────────────┐ ┌─────────────────┐ ┌────────────────────────┐│
│  │   ScanGrid     │ │  QualityMetrics │ │         ROI            ││
│  │• 이미지 그리드  │ │• SNR/CNR/GCNR   │ │• Signal/Background     ││
│  └────────────────┘ └─────────────────┘ └────────────────────────┘│
└────────────────────────────────────────────────────────────────────┘
```

### 디렉토리 구조

```
src/UltrasoundFFTStudio/
├── Models/
│   └── UltrasoundDataset.cs       # 데이터 모델, 설정, ROI, 품질지표
├── Services/
│   ├── Hdf5DataLoader.cs          # HDF5/PICMUS 데이터 로더
│   ├── UltrasoundProcessor.cs     # 신호 처리 파이프라인
│   ├── BeamFormer.cs              # DAS 빔포밍 엔진
│   ├── SignalVisualizer.cs        # 시각화 생성기
│   └── QualityMetricsCalculator.cs # 영상 품질 분석
├── ViewModels/
│   └── MainWindowViewModel.cs     # MVVM ViewModel
├── Views/
│   └── MainWindow.axaml           # 메인 UI
└── Styles/
    └── AppStyles.axaml            # 다크 테마 스타일
```

---

## ⚡ 신호 처리 파이프라인

### 전체 흐름

```
┌─────────┐    ┌─────────┐    ┌─────────┐    ┌──────────┐    ┌─────────┐    ┌─────────┐
│ RF Data │───►│   IQ    │───►│  LPF    │───►│ Envelope │───►│   Log   │───►│ B-mode  │
│         │    │ Demod   │    │         │    │ Detection│    │ Compress│    │ Image   │
└─────────┘    └─────────┘    └─────────┘    └──────────┘    └─────────┘    └─────────┘
    🔵            🟣            🟢            🟠             🔴            ⬜
```

### 1️⃣ IQ 복조 (Quadrature Demodulation)

RF 신호를 baseband 복소 신호로 변환합니다.

```csharp
/// <summary>
/// IQ Demodulation: Hilbert transform + mixing with local oscillator
/// </summary>
public (Complex[] signal, double[] time, double samplingRate) Demodulate(
    Complex[] rfSignal, double[] timeVector, double fs, double centerFreq, int downsampleFactor)
{
    // Step 1: Hilbert 변환으로 해석 신호(Analytic Signal) 생성
    var analyticSignal = HilbertTransform(rfSignal.Select(c => c.Real).ToArray());

    // Step 2: 복소 로컬 오실레이터와 혼합
    var demodulated = new Complex[n];
    for (int i = 0; i < n; i++)
    {
        double t = timeVector[i];
        // e^(-j2πf₀t) - 중심 주파수로 대역 이동
        var lo = Complex.Exp(new Complex(0, -2 * Math.PI * centerFreq * t));
        demodulated[i] = analyticSignal[i] * lo;
    }

    // Step 3: 다운샘플링
    return (decimated, decimatedTime, fs / downsampleFactor);
}
```

**수학적 배경:**

- Hilbert 변환: $\hat{x}(t) = x(t) * \frac{1}{\pi t}$
- 해석 신호: $z(t) = x(t) + j\hat{x}(t)$
- IQ 복조: $s_{IQ}(t) = z(t) \cdot e^{-j2\pi f_0 t}$

### 2️⃣ Hilbert 변환 구현

```csharp
/// <summary>
/// Hilbert transform via FFT
/// 음의 주파수 성분을 제거하여 단측파대 스펙트럼 생성
/// </summary>
private Complex[] HilbertTransform(double[] signal)
{
    int n = signal.Length;
    var spectrum = signal.Select(x => new Complex(x, 0)).ToArray();

    Fourier.Forward(spectrum, FourierOptions.Default);

    // 단측파대 스펙트럼 생성
    // H(f) = 2 for f > 0, 1 for f = 0, 0 for f < 0
    spectrum[0] *= 1;           // DC 성분 유지
    for (int i = 1; i < n/2; i++)
        spectrum[i] *= 2;       // 양의 주파수 2배
    // 음의 주파수 제거
    for (int i = n/2 + 1; i < n; i++)
        spectrum[i] = Complex.Zero;

    Fourier.Inverse(spectrum, FourierOptions.Default);
    return spectrum;
}
```

### 3️⃣ FIR 저역통과 필터 (Windowed-Sinc)

```csharp
/// <summary>
/// Apply FIR low-pass filter using windowed sinc method
/// </summary>
public Complex[] ApplyLowPassFilter(Complex[] signal, double fs,
    double cutoffFreq, int filterOrder, FilterWindowType windowType)
{
    int filterLength = filterOrder | 1;  // 홀수 보장
    int halfOrder = filterLength / 2;
    double fc = cutoffFreq / fs;         // 정규화된 컷오프 주파수

    // Sinc 함수 기반 필터 계수 설계
    var h = new double[filterLength];
    var window = GetWindow(filterLength, windowType);

    for (int i = 0; i < filterLength; i++)
    {
        int m = i - halfOrder;
        // Ideal LPF impulse response: h[m] = sin(2πfc·m) / (πm)
        h[i] = m == 0
            ? 2 * fc
            : Math.Sin(2 * Math.PI * fc * m) / (Math.PI * m);
        h[i] *= window[i];  // 윈도우 적용으로 Gibbs 현상 완화
    }

    // 정규화 및 컨볼루션
    // ...
}
```

**지원 윈도우 함수:**

| 윈도우       | 수식                                      | 특성                 |
| ------------ | ----------------------------------------- | -------------------- |
| **Hanning**  | $0.5(1-\cos(2\pi n/(N-1)))$               | 좋은 주파수 분해능   |
| **Hamming**  | $0.54 - 0.46\cos(2\pi n/(N-1))$           | 낮은 사이드로브      |
| **Blackman** | $0.42 - 0.5\cos(\cdot) + 0.08\cos(\cdot)$ | 매우 낮은 사이드로브 |
| **Kaiser**   | $I_0(\beta\sqrt{1-x^2})/I_0(\beta)$       | 조절 가능한 형상     |

### 4️⃣ 포락선 검출 (Envelope Detection)

```csharp
/// <summary>
/// Compute envelope using |I + jQ| = sqrt(I² + Q²)
/// </summary>
public double[] ComputeEnvelope(Complex[] iqSignal)
{
    return iqSignal.Select(c => c.Magnitude).ToArray();
}
```

### 5️⃣ 로그 압축 (Log Compression)

```csharp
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
        // dB 변환
        double dB = 20 * Math.Log10((envelope[i] + epsilon) / (maxVal + epsilon));
        // 동적 범위로 클리핑 [-dynamicRange, 0] dB
        dB = Math.Max(dB, -dynamicRange);
        // [0, 1]로 정규화
        compressed[i] = (dB + dynamicRange) / dynamicRange;
    }

    return compressed;
}
```

---

## 🎯 DAS 빔포밍 (Delay-And-Sum)

### 평면파 합성 원리

```
        Plane Wave (angle θ)
              ↓ ↓ ↓ ↓ ↓
        ══════════════════  Probe Elements
          │ │ │ │ │ │ │
          ▼ ▼ ▼ ▼ ▼ ▼ ▼     Receive Delays
             ╲   │   ╱
               ╲ │ ╱
                 ●  ← Focus Point (x, z)
```

### 구현 코드

```csharp
/// <summary>
/// Perform DAS beamforming with apodization and plane-wave compounding
/// </summary>
public double[,] BeamformIQ(UltrasoundDataset dataset, ScanGrid scan,
    int[] planeWaveIndices, PipelineSettings settings, IProgress<double>? progress)
{
    foreach (int pwIndex in planeWaveIndices)
    {
        double angle = dataset.Angles[pwIndex];
        double cosAngle = Math.Cos(angle);
        double sinAngle = Math.Sin(angle);

        // 병렬 처리: 깊이(z) 방향
        Parallel.For(0, pixelsZ, iz =>
        {
            double z = scan.ZAxis[iz];
            double rxAperture = z / rxFNumber;  // 동적 개구

            for (int ix = 0; ix < pixelsX; ix++)
            {
                double x = scan.XAxis[ix];

                // 송신 지연 (평면파)
                // τ_tx = (z·cos(θ) + x·sin(θ)) / c
                double txDelay = (z * cosAngle + x * sinAngle) / c0;

                Complex pixelValue = Complex.Zero;
                double apodSum = 0;

                for (int ch = 0; ch < numChannels; ch++)
                {
                    // 수신 지연
                    // τ_rx = √((x_elem - x)² + z²) / c
                    double dx = elementX[ch] - x;
                    double rxDelay = Math.Sqrt(dx * dx + z * z) / c0;
                    double totalTime = txDelay + rxDelay + t0;

                    // 아포다이제이션 (측면 해상도/사이드로브 제어)
                    double apod = ComputeApodization(
                        Math.Abs(elementX[ch] - x), rxAperture, ApodizationType.Tukey25);

                    if (apod > 0)
                    {
                        // Catmull-Rom 스플라인 보간
                        Complex sample = InterpolateCubicIQ(data, ch, pwIndex, 0,
                            totalTime, t0, dt, numSamples);
                        pixelValue += apod * sample;
                        apodSum += apod;
                    }
                }

                beamformedData[iz, ix] += pixelValue / apodSum;
            }
        });
    }
}
```

### 아포다이제이션 함수

```csharp
/// <summary>
/// Compute apodization weight for dynamic focusing
/// </summary>
private double ComputeApodization(double distance, double aperture, ApodizationType type)
{
    double normalized = distance / aperture;
    if (normalized > 1) return 0.0;  // 개구 밖

    return type switch
    {
        ApodizationType.None => 1.0,
        ApodizationType.Hanning => 0.5 * (1 + Math.Cos(Math.PI * normalized)),
        ApodizationType.Hamming => 0.54 + 0.46 * Math.Cos(Math.PI * normalized),
        ApodizationType.Tukey25 => normalized < 0.75
            ? 1.0
            : 0.5 * (1 + Math.Cos(4 * Math.PI * (normalized - 0.75))),
        _ => 1.0
    };
}
```

### Catmull-Rom 스플라인 보간

```csharp
/// <summary>
/// Cubic Catmull-Rom interpolation for sub-sample accuracy
/// </summary>
private Complex InterpolateCubicIQ(Complex[,,,] data, int ch, int pw, int frame,
    double time, double t0, double dt, int numSamples)
{
    double idx = (time - t0) / dt;
    int i1 = (int)Math.Floor(idx);
    double t = idx - i1;

    // Catmull-Rom 스플라인 계수
    var p0 = data[i1 - 1, ch, pw, frame];
    var p1 = data[i1, ch, pw, frame];
    var p2 = data[i1 + 1, ch, pw, frame];
    var p3 = data[i1 + 2, ch, pw, frame];

    double t2 = t * t, t3 = t2 * t;

    return 0.5 * (
        (2 * p1) +
        (-p0 + p2) * t +
        (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 +
        (-p0 + 3 * p1 - 3 * p2 + p3) * t3
    );
}
```

---

## 📊 품질 지표 (Quality Metrics)

### SNR (Signal-to-Noise Ratio)

$$\text{SNR} = 20 \log_{10} \frac{\mu_{\text{signal}}}{\sigma_{\text{background}}}$$

```csharp
public double CalculateSNR(double[,] image, ROI signalROI, ROI backgroundROI)
{
    var signalPixels = GetROIPixels(image, signalROI);
    var backgroundPixels = GetROIPixels(image, backgroundROI);

    double meanSignal = signalPixels.Average();
    double stdBackground = StandardDeviation(backgroundPixels);

    return 20 * Math.Log10(Math.Abs(meanSignal) / stdBackground);
}
```

### CNR (Contrast-to-Noise Ratio)

$$\text{CNR} = 20 \log_{10} \frac{|\mu_{\text{target}} - \mu_{\text{background}}|}{\sqrt{(\sigma^2_{\text{target}} + \sigma^2_{\text{background}})/2}}$$

```csharp
public double CalculateCNR(double[,] image, ROI targetROI, ROI backgroundROI)
{
    double meanTarget = targetPixels.Average();
    double meanBackground = backgroundPixels.Average();
    double pooledStd = Math.Sqrt((varTarget + varBackground) / 2);

    return 20 * Math.Log10(Math.Abs(meanTarget - meanBackground) / pooledStd);
}
```

### GCNR (Generalized CNR)

히스토그램 기반 overlap 측정:

$$\text{GCNR} = 1 - \text{OVL}(p_{\text{target}}, p_{\text{background}})$$

```csharp
public double CalculateGCNR(double[,] image, ROI targetROI, ROI backgroundROI, int numBins = 100)
{
    // 히스토그램 생성 및 정규화
    // ...

    // Overlap 계산 (PDF의 최솟값 합)
    double overlap = 0;
    for (int i = 0; i < numBins; i++)
        overlap += Math.Min(histTarget[i], histBackground[i]);

    return 1 - overlap;  // 0~1 범위, 1이 최적
}
```

### ENL (Equivalent Number of Looks)

스펙클 품질 지표:

$$\text{ENL} = \frac{\mu^2}{\sigma^2}$$

```csharp
public double CalculateENL(double[,] image, ROI roi)
{
    double mean = pixels.Average();
    double variance = Variance(pixels);
    return (mean * mean) / variance;  // 높을수록 균일
}
```

---

## 📁 PICMUS 데이터셋

### 데이터 카테고리

| 카테고리       | 설명                | 용도          |
| -------------- | ------------------- | ------------- |
| **Simulation** | Field II 시뮬레이션 | 알고리즘 검증 |
| **Experiment** | 팬텀 측정           | 실험적 검증   |
| **In-vivo**    | 경동맥 초음파       | 임상 적용     |

### HDF5 데이터 구조

```
/US/US_DATASET0000/
├── data/
│   ├── real      [firings, channels, samples] - 실수부
│   └── imag      [firings, channels, samples] - 허수부
├── probe_geometry   [3, channels] - 소자 위치 (x, y, z)
├── angles          [firings] - 평면파 각도 (radians)
├── sampling_frequency  - 샘플링 주파수 (Hz)
├── modulation_frequency - 중심 주파수 (Hz), 0=RF
├── sound_speed     - 음속 (m/s)
└── initial_time    - 첫 샘플 시간 (s)
```

### 지원 데이터셋

```csharp
public static readonly DatasetInfo[] AvailableDatasets = new[]
{
    // Simulation
    new DatasetInfo("Resolution (Sim, RF)", "simulation/resolution_distorsion/...rf.hdf5"),
    new DatasetInfo("Resolution (Sim, IQ)", "simulation/resolution_distorsion/...iq.hdf5"),
    new DatasetInfo("Contrast (Sim, RF)", "simulation/contrast_speckle/...rf.hdf5"),

    // Experiment
    new DatasetInfo("Resolution (Exp, RF)", "experiments/resolution_distorsion/...rf.hdf5"),
    new DatasetInfo("Contrast (Exp, RF)", "experiments/contrast_speckle/...rf.hdf5"),

    // In-vivo
    new DatasetInfo("Carotid Cross (RF)", "in_vivo/carotid_cross/...rf.hdf5"),
    new DatasetInfo("Carotid Long (RF)", "in_vivo/carotid_long/...rf.hdf5"),
};
```

---

## 🎨 UI/UX 설계

### 다크 테마 컬러 팔레트

```css
--background-primary: #0d1117; /* 메인 배경 */
--background-secondary: #161b22; /* 패널 배경 */
--border: #30363d; /* 경계선 */
--text-primary: #c9d1d9; /* 주요 텍스트 */
--text-secondary: #8b949e; /* 보조 텍스트 */

/* 처리 단계별 색상 */
--accent-rf: #58a6ff; /* 🔵 RF Signal */
--accent-iq: #a371f7; /* 🟣 IQ Demodulated */
--accent-lpf: #7ee787; /* 🟢 Low-Pass Filtered */
--accent-envelope: #ffa657; /* 🟠 Envelope */
--accent-bmode: #f97583; /* 🔴 B-mode */
```

### 처리 단계별 색상 코딩

| 단계      | 색상      | 의미        |
| --------- | --------- | ----------- |
| RF Signal | 🔵 Blue   | 원시 데이터 |
| IQ Demod  | 🟣 Purple | 복소 변환   |
| LPF       | 🟢 Green  | 필터링 완료 |
| Envelope  | 🟠 Orange | 진폭 추출   |
| B-mode    | 🔴 Red    | 최종 영상   |

---

## ⚙️ 성능 최적화

### 병렬 처리 전략

```csharp
// 빔포밍: 깊이 방향 병렬화
Parallel.For(0, pixelsZ, iz => {
    // 각 깊이 라인 독립 처리
    for (int ix = 0; ix < pixelsX; ix++)
    {
        // DAS 연산
    }
});

// 2D Hilbert: 열 방향 병렬화
Parallel.For(0, cols, x => {
    // 각 열에 대해 FFT → 단측파대 → IFFT
});
```

### 연산 복잡도

| 연산          | 복잡도                 | 비고                     |
| ------------- | ---------------------- | ------------------------ |
| FFT (MathNet) | $O(N \log N)$          | Cooley-Tukey             |
| FIR 필터      | $O(N \cdot M)$         | N=신호, M=탭 수          |
| DAS 빔포밍    | $O(P \cdot C \cdot W)$ | P=픽셀, C=채널, W=평면파 |
| 스플라인 보간 | $O(1)$ per sample      | Catmull-Rom              |

### 메모리 관리

- **IDisposable 패턴**: SKBitmap 리소스 자동 해제
- **배열 재사용**: 큰 배열 풀링으로 GC 부하 감소
- **지연 로딩**: HDF5 데이터 온디맨드 읽기

---

## 🔮 면접 포인트

### 기술적 깊이 질문

1. **FFT 기반 신호 처리**

   - 왜 주파수 도메인에서 필터링하는가?
   - Hilbert 변환의 원리와 구현 방법
   - 윈도우 함수의 trade-off (주엽 폭 vs 사이드로브)

2. **의료 영상 처리**

   - B-mode 영상의 물리적 의미
   - DAS vs Adaptive Beamforming (MVDR, MUSIC)
   - 품질 지표의 임상적 의의

3. **소프트웨어 설계**
   - MVVM 패턴의 장점과 데이터 바인딩
   - 비동기 처리와 UI 응답성 유지
   - Cross-platform 고려사항

### 확장 가능성

| 영역       | 확장 방향                              |
| ---------- | -------------------------------------- |
| **빔포밍** | Coherent Compounding, MVDR, Eigenspace |
| **실시간** | GPU 가속 (CUDA/Metal/OpenCL)           |
| **3D**     | 볼륨 렌더링, 4D 영상                   |
| **AI**     | 딥러닝 기반 노이즈 제거, 초해상도      |

---

## 📚 참고 자료

### 논문

- Rodriguez-Molares, A., et al. "PICMUS Dataset" - IEEE IUS 2016
- Jensen, J.A. "Field II: A Program for Simulating Ultrasound Systems"

### 서적

- Szabo, T.L. "Diagnostic Ultrasound Imaging: Inside Out"
- Oppenheim & Schafer "Discrete-Time Signal Processing"

### 온라인

- [PICMUS Challenge](https://www.creatis.insa-lyon.fr/Challenge/IEEE_IUS_2016/)
- [Avalonia UI Documentation](https://docs.avaloniaui.net/)
- [MathNet.Numerics](https://numerics.mathdotnet.com/)

---

## 📄 라이선스

LGPL-3.0 License

---

<p align="center">
  <strong>Ultrasound FFT Filtering Studio</strong><br>
  From RF Signal to B-mode Image — Visualize Every Step<br><br>
  Made with ❤️ for Medical Imaging Research
</p>
