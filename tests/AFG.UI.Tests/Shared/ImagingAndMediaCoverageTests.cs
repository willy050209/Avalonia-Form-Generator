using System.Net;
using System.Net.Http;
using System.Numerics;
using System.Reflection;
using AFG.Core.Enums;
using AFG.Shared.Controls;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using FluentAssertions;
using CoreStretch = AFG.Core.Enums.Stretch;

namespace AFG.UI.Tests.Shared;

public class ImagingAndMediaCoverageTests
{
    private readonly struct AddOneVectorTransform : IVectorTransform
    {
        public Vector<byte> Transform(Vector<byte> vector) => vector ^ Vector<byte>.One;
        public void TransformRemainder(ref byte b, ref byte g, ref byte r, ref byte a)
        {
            b ^= 1; g ^= 1; r ^= 1;
        }
    }

    private readonly struct InvertPixelProcessor : IPixelProcessor
    {
        public void Process(ref byte b, ref byte g, ref byte r, ref byte a)
        {
            b = (byte)(255 - b);
            g = (byte)(255 - g);
            r = (byte)(255 - r);
        }
    }

    private readonly struct GradientLocationProcessor : IPixelLocationProcessor
    {
        public void Process(int x, int y, ref byte b, ref byte g, ref byte r, ref byte a)
        {
            b = (byte)(x & 255);
            g = (byte)(y & 255);
        }
    }

    private readonly struct FillRowProcessor : IRowPixelProcessor
    {
        public void ProcessRow(int y, Span<byte> rowBytes, int width)
        {
            for (int i = 0; i < width * 4; i += 4)
            {
                rowBytes[i] = 100;
                rowBytes[i + 3] = 255;
            }
        }
    }

    private readonly struct ClampBiasPostProcessor : IConvolutionPostProcessor
    {
        public void PostProcess(int x, int y, ref float b, ref float g, ref float r, ref float a)
        {
            r = Math.Clamp(r + 5f, 0f, 255f);
        }
    }

    private sealed class FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }

    private static byte[] CreateTinyPngBytes(int width = 8, int height = 8)
    {
        using var wb = BitmapExtensions.CreateInitializedBitmap(width, height, Color.FromArgb(255, 80, 140, 200));
        using var ms = new MemoryStream();
#pragma warning disable CS0618
        wb.Save(ms);
#pragma warning restore CS0618
        return ms.ToArray();
    }

    private static WriteableBitmap CreatePatternBitmap(int width, int height)
    {
        var wb = BitmapExtensions.CreateInitializedBitmap(width, height, Color.FromArgb(200, 60, 120, 180));
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                wb.SetPixel(x, y, Color.FromArgb((byte)(150 + ((x + y) % 105)), (byte)((x * 37) & 255), (byte)((y * 53) & 255), (byte)(((x + y) * 19) & 255)));
            }
        }
        return wb;
    }

    [AvaloniaFact]
    public void SimdHardware_And_BitmapExtensions_ShouldCoverAllModesAndSizes()
    {
        _ = SimdHardware.IsHardwareAccelerated;
        _ = SimdHardware.HasVector512;
        _ = SimdHardware.HasVector256;
        _ = SimdHardware.HasVector128;
        SimdHardware.PreferredVectorByteCount.Should().BeGreaterThanOrEqualTo(4);
        SimdHardware.PreferredPixelBatchCount.Should().BeGreaterThanOrEqualTo(1);

        // Argument validation
        Action nullConvertWb = () => _ = ((Bitmap)null!).ConvertToWriteableBitmap();
        nullConvertWb.Should().Throw<ArgumentNullException>();
        Action nullConvertRtb = () => _ = ((Bitmap)null!).ConvertToRenderTargetBitmap();
        nullConvertRtb.Should().Throw<ArgumentNullException>();

        // CreateInitializedBitmap + conversions + GetPixel/SetPixel bounds
        using var doubleWb = BitmapHelper.CreateInitializedBitmap(5.4, 4.2, Colors.Red);
        doubleWb.PixelSize.Width.Should().Be(5);
        doubleWb.SetPixel(-1, 0, Colors.Blue);
        doubleWb.SetPixel(100, 0, Colors.Blue);
        doubleWb.GetPixel(-1, 0).Should().Be(Colors.Transparent);
        doubleWb.GetPixel(0, 100).Should().Be(Colors.Transparent);
        doubleWb.SetPixel(2, 2, Color.FromArgb(255, 10, 20, 30));
        var px = doubleWb.GetPixel(2, 2);
        px.R.Should().Be(10);
        px.G.Should().Be(20);
        px.B.Should().Be(30);

        BitmapExtensions.ConvertToWriteableBitmap(doubleWb).Should().BeSameAs(doubleWb);
        using var rtb = BitmapHelper.ConvertToRenderTargetBitmap(doubleWb);
        rtb.ConvertToRenderTargetBitmap().Should().BeSameAs(rtb);
        using var wbFromRtb = BitmapHelper.ConvertToWriteableBitmap(rtb);
        wbFromRtb.PixelSize.Should().Be(doubleWb.PixelSize);

        // ProcessPixels overloads across sizes (width 3 hits Vector128/256 false tail checks!) and modes
        foreach (int width in new[] { 1, 3, 7, 15, 35 })
        {
            using var wb = CreatePatternBitmap(width, 4);
            foreach (PixelProcessingMode mode in Enum.GetValues<PixelProcessingMode>())
            {
                wb.ProcessPixels(new AddOneVectorTransform(), mode);
                wb.ProcessPixelsPerPixel(new InvertPixelProcessor(), mode);
                wb.ProcessPixelsLocation(new GradientLocationProcessor(), mode);
                wb.ProcessPixelsRow(new FillRowProcessor(), mode);

                wb.ProcessPixels(v => v ^ Vector<byte>.One, (ref byte b, ref byte g, ref byte r, ref byte a) => b ^= 1, mode);
                unsafe
                {
                    wb.ProcessPixels((byte* ptr, int count) => { if (count > 0) ptr[0] ^= 1; }, (ref byte b, ref byte g, ref byte r, ref byte a) => g ^= 1, mode);
                }
                wb.ProcessPixels((Span<byte> span) => { if (!span.IsEmpty) span[0] ^= 1; }, (ref byte b, ref byte g, ref byte r, ref byte a) => r ^= 1, mode);
                wb.ProcessPixels((ref byte b, ref byte g, ref byte r, ref byte a) => b = 128, mode);
                wb.ProcessPixels((int x, int y, ref byte b, ref byte g, ref byte r, ref byte a) => g = 128, mode);

                wb.ApplyGrayscale(mode);
                wb.ApplyInvert(mode);
            }

            wb.ProcessPixelsSimdHardware(new AddOneVectorTransform());
            wb.ProcessPixelsSimdHardware(v => v ^ Vector<byte>.One, (ref byte b, ref byte g, ref byte r, ref byte a) => b ^= 1);

            // BitmapHelper static forwarding wrappers
            BitmapHelper.SetPixel(wb, 0, 0, Colors.Green);
            _ = BitmapHelper.GetPixel(wb, 0, 0);
            BitmapHelper.ProcessPixels(wb, new AddOneVectorTransform());
            BitmapHelper.ProcessPixelsSimdHardware(wb, new AddOneVectorTransform());
            BitmapHelper.ProcessPixelsPerPixel(wb, new InvertPixelProcessor());
            BitmapHelper.ProcessPixelsLocation(wb, new GradientLocationProcessor());
            BitmapHelper.ProcessPixelsRow(wb, new FillRowProcessor());
            BitmapHelper.ProcessPixels(wb, v => v);
            unsafe { BitmapHelper.ProcessPixels(wb, (byte* _, int _) => { }); }
            BitmapHelper.ProcessPixels(wb, (Span<byte> _) => { });
            BitmapHelper.ProcessPixelsSimdHardware(wb, v => v);
            BitmapHelper.ApplyInvert(wb);
            BitmapHelper.ProcessPixels(wb, (ref byte _, ref byte _, ref byte _, ref byte _) => { });
            BitmapHelper.ProcessPixels(wb, (int _, int _, ref byte _, ref byte _, ref byte _, ref byte _) => { });
            using var gCopy = BitmapHelper.ToGrayscale(wb);
            BitmapHelper.ApplyGrayscale(gCopy);
            using var eCopy = BitmapHelper.DetectEdges(wb, 10.0);
            BitmapHelper.ApplySobel(eCopy, 10.0);
            using var bCopy = BitmapHelper.ApplyBlur(wb, 1);
            BitmapHelper.ApplyGaussianBlur(bCopy, 1);
            BitmapHelper.ApplyBoxBlur(bCopy, 1);
            using var sCopy = BitmapHelper.Sharpen(wb, 1.0f);
            BitmapHelper.ApplySharpen(sCopy, 1.0f);
            using var uCopy = BitmapHelper.UnsharpMask(wb, 1, 1.0f, 5.0f);
            BitmapHelper.ApplyUnsharpMask(uCopy, 1, 1.0f, 5.0f);

            // Extension methods on Bitmap/WriteableBitmap directly
            using var extGray = wb.ToGrayscale(PixelProcessingMode.Sequential);
            using var extEdges = wb.DetectEdges(5.0, PixelProcessingMode.SequentialVectorized);
            extEdges.ApplySobel(5.0, PixelProcessingMode.Parallel);
            using var extBlur = wb.ApplyBlur(1, PixelProcessingMode.Sequential);
            extBlur.ApplyGaussianBlur(1, PixelProcessingMode.Parallel);
            extBlur.ApplyBoxBlur(1, PixelProcessingMode.SequentialVectorized);
            using var extSharp = wb.Sharpen(0.8f, true, PixelProcessingMode.Sequential);
            extSharp.ApplySharpen(0.8f, true, PixelProcessingMode.Parallel);
            using var extUnsharp = wb.UnsharpMask(1, 1.2f, 2.0f, 0.9f, PixelProcessingMode.Sequential);
            extUnsharp.ApplyUnsharpMask(1, 1.2f, 2.0f, 0.9f, PixelProcessingMode.Parallel);

            BitmapHelper.ApplyConvolution(wb, ConvolutionKernel.Identity);
            BitmapHelper.ApplyConvolution(wb, ConvolutionKernel.Sharpen, new ClampBiasPostProcessor());
            using var c1 = BitmapHelper.Convolve(wb, ConvolutionKernel.Emboss);
            using var c2 = BitmapHelper.Convolve(wb, ConvolutionKernel.Emboss, new ClampBiasPostProcessor());
        }
    }

    [AvaloniaFact]
    public void BitmapHelper_LoadBitmap_ShouldCoverLocalHttpAvaresAndDiskFallback()
    {
        BitmapHelper.LoadBitmap(null).Should().BeNull();
        BitmapHelper.LoadBitmap("   ").Should().BeNull();

        var pngBytes = CreateTinyPngBytes(6, 6);
        var tempPng = Path.Combine(Path.GetTempPath(), $"afg_bm_{Guid.NewGuid():N}.png");
        var badFile = Path.Combine(Path.GetTempPath(), $"afg_bad_{Guid.NewGuid():N}.png");
        var diskFallbackName = $"afg_fallback_{Guid.NewGuid():N}.png";
        var diskFallbackPath = Path.Combine(AppContext.BaseDirectory, diskFallbackName);
        try
        {
            File.WriteAllBytes(tempPng, pngBytes);
            File.WriteAllText(badFile, "not a png");
            File.WriteAllBytes(diskFallbackPath, pngBytes);

            using (var loaded = BitmapHelper.LoadBitmap(tempPng))
            {
                loaded.Should().NotBeNull();
                loaded!.PixelSize.Width.Should().Be(6);
            }

            BitmapHelper.LoadBitmap(badFile).Should().BeNull();
            BitmapHelper.LoadBitmap("avares://NonExistentAsm/Assets/nope.png").Should().BeNull();

            using (var diskLoaded = BitmapHelper.LoadBitmap(diskFallbackName))
            {
                diskLoaded.Should().NotBeNull();
            }

            BitmapHelper.LoadBitmap("completely_missing_rel_file_xyz.png").Should().BeNull();

            // Mock HTTP success & HTTP failure
            BitmapExtensions.TestHttpClientFactory = () => new HttpClient(new FakeHttpMessageHandler(req =>
                req.RequestUri!.ToString().Contains("ok.png")
                    ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(pngBytes) }
                    : new HttpResponseMessage(HttpStatusCode.NotFound)));

            using (var httpBmp = BitmapHelper.LoadBitmap("https://example.invalid/ok.png"))
            {
                httpBmp.Should().NotBeNull();
            }
            BitmapHelper.LoadBitmap("http://example.invalid/missing.png").Should().BeNull();
        }
        finally
        {
            BitmapExtensions.TestHttpClientFactory = null;
            if (File.Exists(tempPng)) File.Delete(tempPng);
            if (File.Exists(badFile)) File.Delete(badFile);
            if (File.Exists(diskFallbackPath)) File.Delete(diskFallbackPath);
        }
    }

    [AvaloniaFact]
    public void ImageConvolution_ShouldCoverKernelsOptionsAndAllVectorBranches()
    {
        // Factory validation & normalization
        Action nullWeights = () => ConvolutionKernel.Create2D((float[,])null!);
        nullWeights.Should().Throw<ArgumentNullException>();
        Action even2D = () => ConvolutionKernel.Create2D(new float[2, 2]);
        even2D.Should().Throw<ArgumentException>();
        Action evenSpan = () => ConvolutionKernel.Create2D([1f, 2f, 3f, 4f], 2, 2);
        evenSpan.Should().Throw<ArgumentException>();
        Action mismatchSpan = () => ConvolutionKernel.Create2D([1f, 2f], 3, 3);
        mismatchSpan.Should().Throw<ArgumentException>();
        Action emptySepH = () => ConvolutionKernel.CreateSeparable([], [1f]);
        emptySepH.Should().Throw<ArgumentException>();
        Action emptySepV = () => ConvolutionKernel.CreateSeparable([1f], []);
        emptySepV.Should().Throw<ArgumentException>();
        Action evenSepH = () => ConvolutionKernel.CreateSeparable([1f, 1f], [1f]);
        evenSepH.Should().Throw<ArgumentException>();
        Action evenSepV = () => ConvolutionKernel.CreateSeparable([1f], [1f, 1f]);
        evenSepV.Should().Throw<ArgumentException>();
        Action nullGrad = () => ConvolutionKernel.CreateGradient(null!, new float[3, 3]);
        nullGrad.Should().Throw<ArgumentNullException>();
        Action mismatchGrad = () => ConvolutionKernel.CreateGradient(new float[3, 3], new float[5, 5]);
        mismatchGrad.Should().Throw<ArgumentException>();
        Action evenGrad = () => ConvolutionKernel.CreateGradient(new float[2, 2], new float[2, 2]);
        evenGrad.Should().Throw<ArgumentException>();
        Action evenGradSpan = () => ConvolutionKernel.CreateGradient([1f, 2f, 3f, 4f], [1f, 2f, 3f, 4f], 2, 2);
        evenGradSpan.Should().Throw<ArgumentException>();
        Action badGradSpanLen = () => ConvolutionKernel.CreateGradient([1f], [1f], 3, 3);
        badGradSpanLen.Should().Throw<ArgumentException>();
        Action badSharpen = () => ConvolutionKernel.CreateSharpen(-1f);
        badSharpen.Should().Throw<ArgumentOutOfRangeException>();
        ConvolutionKernel.CreateGaussian(0).Name.Should().Contain("r=1");
        ConvolutionKernel.CreateBox(0).Name.Should().Contain("r=1");
        Action badUnsharpAmt = () => ImageConvolution.ApplyUnsharpMask(BitmapExtensions.CreateInitializedBitmap(4, 4), amount: -1f);
        badUnsharpAmt.Should().Throw<ArgumentOutOfRangeException>();
        Action badUnsharpThresh = () => ImageConvolution.ApplyUnsharpMask(BitmapExtensions.CreateInitializedBitmap(4, 4), threshold: -1f);
        badUnsharpThresh.Should().Throw<ArgumentOutOfRangeException>();

        var k2d = ConvolutionKernel.Create2D(new float[,] { { 0, -1, 0 }, { -1, 5, -1 }, { 0, -1, 0 } }, normalize: true)
            .WithFactor(1.5f).WithBias(2.0f).Normalized();
        _ = k2d.RadiusX;
        _ = k2d.RadiusY;

        var k2dSpan = ConvolutionKernel.Create2D([0f, -1f, 0f, -1f, 5f, -1f, 0f, -1f, 0f], 3, 3, normalize: true);
        k2dSpan.Width.Should().Be(3);
        _ = ConvolutionKernel.EdgeDetect.Normalized();
        float dummy = 0f;
        new IdentityConvolutionPostProcessor().PostProcess(0, 0, ref dummy, ref dummy, ref dummy, ref dummy);

        var kSep = ConvolutionKernel.CreateSeparable([1f, 2f, 1f], [1f, 2f, 1f], normalize: true)
            .WithFactor(1.0f).Normalized();
        _ = kSep.Name;

        var kGrad = ConvolutionKernel.CreateGradient([ -1f, 0f, 1f, -2f, 0f, 2f, -1f, 0f, 1f ], [ -1f, -2f, -1f, 0f, 0f, 0f, 1f, 2f, 1f ], 3, 3)
            .Normalized(); // no-op branch on GradientDual2D

        ConvolutionKernel[] presets =
        [
            ConvolutionKernel.Identity,
            ConvolutionKernel.Sharpen,
            ConvolutionKernel.StrongSharpen,
            ConvolutionKernel.Emboss,
            ConvolutionKernel.EdgeDetect,
            ConvolutionKernel.Laplacian4,
            ConvolutionKernel.Laplacian8,
            ConvolutionKernel.UnsharpMask5x5,
            ConvolutionKernel.Sobel,
            ConvolutionKernel.Prewitt,
            ConvolutionKernel.Scharr,
            ConvolutionKernel.CreateGaussian(2),
            ConvolutionKernel.CreateBox(1),
            ConvolutionKernel.CreateSharpen(1.5f, eightNeighbor: true),
            k2d,
            kSep,
            kGrad
        ];

        // Cover all sizes (1x1 pure border, 3x3 tiny, 11x6 Vector128, 35x8 Vector256+Vector128+scalar)
        foreach (int width in new[] { 1, 3, 11, 35 })
        {
            using var src = CreatePatternBitmap(width, 7);

            foreach (var kernel in presets)
            {
                using var copy = src.Convolve(kernel);
                using var copyPost = src.Convolve(kernel, new ClampBiasPostProcessor());
                copy.ApplyConvolution(kernel);
                copy.ApplyConvolution(kernel, new ClampBiasPostProcessor());
            }

            // Matrix2D permutations: BorderModes + AlphaModes + Bias + Custom PostProcessor + Modes
            foreach (ConvolutionBorderMode border in Enum.GetValues<ConvolutionBorderMode>())
            {
                foreach (ConvolutionAlphaMode alpha in Enum.GetValues<ConvolutionAlphaMode>())
                {
                    var opts = new ConvolutionOptions(border, alpha, ProcessingMode: PixelProcessingMode.SequentialVectorized);
                    src.ApplyConvolution(ConvolutionKernel.Emboss.WithBias(10f), opts);
                    using var postRes = src.Convolve(ConvolutionKernel.Sharpen, new ClampBiasPostProcessor(), opts with { ProcessingMode = PixelProcessingMode.Sequential });
                }
            }

            // Separable1D permutations
            var gauss = ConvolutionKernel.CreateGaussian(2).WithBias(1f);
            foreach (PixelProcessingMode mode in Enum.GetValues<PixelProcessingMode>())
            {
                foreach (ConvolutionAlphaMode alpha in Enum.GetValues<ConvolutionAlphaMode>())
                {
                    foreach (ConvolutionBorderMode border in Enum.GetValues<ConvolutionBorderMode>())
                    {
                        var opts = new ConvolutionOptions(border, alpha, ProcessingMode: mode);
                        src.ApplyConvolution(gauss, opts);
                    }
                }
                using var sepPost = src.Convolve(gauss, new ClampBiasPostProcessor(), new ConvolutionOptions(ProcessingMode: mode));
            }

            // GradientDual2D permutations: Luminance vs MaxRgb vs PerChannel, L1 vs L2, threshold > 0 vs 0, Alpha Preserve vs Convolve
            foreach (GradientChannelMode ch in Enum.GetValues<GradientChannelMode>())
            {
                foreach (ConvolutionAlphaMode alphaMode in Enum.GetValues<ConvolutionAlphaMode>())
                {
                    foreach (GradientNormMode norm in Enum.GetValues<GradientNormMode>())
                    {
                        foreach (float thresh in new[] { 0f, 30f })
                        {
                            var opts = new ConvolutionOptions(
                                ConvolutionBorderMode.Reflect,
                                alphaMode,
                                ch,
                                norm,
                                thresh,
                                PixelProcessingMode.SequentialVectorized);
                            src.ApplyConvolution(ConvolutionKernel.Sobel.WithBias(5f), opts);
                            using var gp = src.Convolve(ConvolutionKernel.Scharr, new ClampBiasPostProcessor(), opts with { ProcessingMode = PixelProcessingMode.Parallel });
                        }
                    }
                }
            }

            // Invalid border mode fallback branch on tiny 3x3 bitmap
            using var tiny3 = CreatePatternBitmap(3, 3);
            tiny3.ApplyConvolution(ConvolutionKernel.Identity, new ConvolutionOptions((ConvolutionBorderMode)99));

            // GradientDual2D with Sequential/Parallel & Zero/Wrap borders
            src.ApplyConvolution(ConvolutionKernel.Sobel, new ConvolutionOptions(ConvolutionBorderMode.Zero, ConvolutionAlphaMode.Convolve, GradientChannelMode.Luminance, GradientNormMode.L1, 10f, PixelProcessingMode.Sequential));
            src.ApplyConvolution(ConvolutionKernel.Sobel, new ConvolutionOptions(ConvolutionBorderMode.Wrap, ConvolutionAlphaMode.Preserve, GradientChannelMode.PerChannelRgb, GradientNormMode.L2, 0f, PixelProcessingMode.Parallel));

            // UnsharpMask permutations across threshold & modes
            ImageConvolution.ApplyUnsharpMask(src, radius: 1, amount: 1.5f, threshold: 0f);
            ImageConvolution.ApplyUnsharpMask(src, radius: 2, amount: 1.5f, threshold: 10f, options: new ConvolutionOptions(ProcessingMode: PixelProcessingMode.SequentialVectorized));
            ImageConvolution.ApplyUnsharpMask(src, radius: 1, amount: 1.5f, threshold: 10f, options: new ConvolutionOptions(ProcessingMode: PixelProcessingMode.Parallel));
            ImageConvolution.ApplyUnsharpMask(src, radius: 1, amount: 0f, threshold: 0f); // early exit amount == 0
            using var um = ImageConvolution.UnsharpMask(src, radius: 1, amount: 1.2f, threshold: 5f);
            ImageConvolution.ApplySharpen(src, 1.2f, eightNeighbor: true);
            using var sh = ImageConvolution.Sharpen(src, 1.2f, eightNeighbor: false);
        }
    }

    [AvaloniaFact]
    public async Task MediaPlayerControl_ShouldCoverPropertiesPlaybackHttpAndFrameCapture()
    {
        var player = new MediaPlayerControl { Width = 320, Height = 240 };
        var win = new Window { Width = 360, Height = 280, Content = player };
        win.Show();

        var pngBytes = CreateTinyPngBytes(16, 16);
        var pngPath = Path.Combine(Path.GetTempPath(), $"afg_mp_{Guid.NewGuid():N}.png");
        var txtPath = Path.Combine(Path.GetTempPath(), $"afg_mp_{Guid.NewGuid():N}.txt");
        try
        {
            File.WriteAllBytes(pngPath, pngBytes);
            File.WriteAllText(txtPath, "video stream placeholder");

            int opened = 0, ended = 0, failed = 0, posChanged = 0, volChanged = 0, stateChanged = 0, captured = 0;
            player.MediaOpened += (_, _) => opened++;
            player.MediaEnded += (_, _) => ended++;
            player.MediaFailed += (_, _) => failed++;
            player.PositionChanged += (_, _) => posChanged++;
            player.VolumeChanged += (_, _) => volChanged++;
            player.StateChanged += (_, _) => stateChanged++;
            player.FrameCaptured += (_, _) => captured++;

            // Properties & clamping
            player.Volume = 2.0;
            player.Volume.Should().Be(1.0);
            player.SetVolume(-0.5);
            player.Volume.Should().Be(0.0);
            player.SetVolume(0.8);
            player.SetSpeedRatio(0.01);
            player.SpeedRatio.Should().Be(0.1);
            player.SpeedRatio = 1.5;
            player.Stretch = CoreStretchToAvalonia(CoreStretch.Fill);
            player.AutoPlay = true;
            player.IsLooping = false;
            player.Duration = TimeSpan.Zero;

            // Play / Pause / Stop / Seek
            player.Pause(); // non-playing no-op
            player.Play(); // resets Duration <= 0 to 30s
            player.Duration.Should().Be(TimeSpan.FromSeconds(30));
            player.State.Should().Be(MediaState.Playing);
            player.Seek(-1.0);
            player.Position.Should().Be(TimeSpan.Zero);
            player.Seek(5.0);
            player.Position.Should().Be(TimeSpan.FromSeconds(5));
            player.Seek(999.0);
            player.Position.Should().Be(TimeSpan.FromSeconds(30));

            // Tick advancing, looping, and end
            var onTick = typeof(MediaPlayerControl).GetMethod("OnPlaybackTick", BindingFlags.Instance | BindingFlags.NonPublic)!;
            player.Position = TimeSpan.FromSeconds(1);
            onTick.Invoke(player, [null, EventArgs.Empty]); // normal advance

            player.IsLooping = true;
            player.Position = TimeSpan.FromSeconds(30);
            onTick.Invoke(player, [null, EventArgs.Empty]); // loops to Zero
            player.Position.Should().Be(TimeSpan.Zero);

            player.IsLooping = false;
            player.Position = TimeSpan.FromSeconds(30);
            onTick.Invoke(player, [null, EventArgs.Empty]); // stops & raises MediaEnded
            player.State.Should().Be(MediaState.Stopped);
            ended.Should().Be(1);

            player.Pause(); // Stopped -> no-op
            player.Play();
            player.Pause(); // Playing -> Paused
            player.State.Should().Be(MediaState.Paused);
            player.Stop();

            // UI button & slider handlers (including _isUserSeeking == true while Position updates)
            var playBtn = typeof(MediaPlayerControl).GetField("_btnPlayPause", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(player) as Button;
            var stopBtn = typeof(MediaPlayerControl).GetField("_btnStop", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(player) as Button;
            var seekSlider = typeof(MediaPlayerControl).GetField("_seekSlider", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(player) as Slider;
            playBtn!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); // Play
            playBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); // Pause
            stopBtn!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); // Stop
            seekSlider!.Value = 50;
            seekSlider.RaiseEvent(new PointerPressedEventArgs(seekSlider, new Avalonia.Input.Pointer(1, PointerType.Mouse, true), player, new Point(10, 5), 0, new PointerPointProperties(), KeyModifiers.None));
            player.Position = TimeSpan.FromSeconds(2); // _isUserSeeking == true branch
            seekSlider.RaiseEvent(new PointerReleasedEventArgs(seekSlider, new Avalonia.Input.Pointer(1, PointerType.Mouse, true), player, new Point(10, 5), 0, new PointerPointProperties(), KeyModifiers.None, MouseButton.Left));
            player.Duration = TimeSpan.Zero;
            player.Play();
            onTick.Invoke(player, [null, EventArgs.Empty]); // Duration <= Zero vs > Zero
            player.Stop();

            // CaptureFrame when CurrentFrame is null (RenderTargetBitmap path)
            using (var rtbFrame = await player.CaptureFrameAsync())
            {
                rtbFrame.Should().NotBeNull();
            }

            // Load null/empty, local PNG, non-image file, HTTP valid & HTTP non-image
            await player.LoadAsync(null);
            await player.LoadAsync("   ");
            player.Load(pngPath);
            await player.LoadAsync(pngPath);
            player.CurrentFrame.Should().NotBeNull();

            // CaptureFrame when CurrentFrame is Bitmap
            using (var bmpFrame = player.CaptureFrame())
            {
                bmpFrame.Should().NotBeNull();
            }

            await player.LoadAsync(txtPath);
            player.CurrentFrame.Should().BeNull();

            MediaPlayerControl.TestHttpClientFactory = () => new HttpClient(new FakeHttpMessageHandler(req =>
                req.RequestUri!.ToString().Contains("frame.png")
                    ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(pngBytes) }
                    : new HttpResponseMessage(HttpStatusCode.BadGateway)));

            await player.LoadAsync("https://example.invalid/frame.png");
            player.CurrentFrame.Should().NotBeNull();
            await player.LoadAsync("http://example.invalid/stream.mp4");
            player.Source = null; // OnSourceChanged -> empty

            // Exercise Buffering & Error UI states via State property reflection
            var setState = typeof(MediaPlayerControl).GetProperty(nameof(MediaPlayerControl.State))!;
            setState.SetValue(player, MediaState.Buffering);
            setState.SetValue(player, MediaState.Error);

            // AutoPlay = false & 0x0 detached CaptureFrame & getters
            _ = player.Source;
            _ = player.Stretch;
            player.AutoPlay = false;
            await player.LoadAsync(pngPath);
            await player.LoadAsync(txtPath);
            var zeroBoundsPlayer = new MediaPlayerControl();
            zeroBoundsPlayer.CaptureFrame().Should().BeNull();
            onTick.Invoke(zeroBoundsPlayer, [null, EventArgs.Empty]); // State != Playing
            zeroBoundsPlayer.Play();
            zeroBoundsPlayer.IsLooping = true;
            zeroBoundsPlayer.Position = TimeSpan.FromSeconds(30);
            onTick.Invoke(zeroBoundsPlayer, [null, EventArgs.Empty]); // looping with no subscribers
            zeroBoundsPlayer.IsLooping = false;
            zeroBoundsPlayer.Position = TimeSpan.FromSeconds(30);
            onTick.Invoke(zeroBoundsPlayer, [null, EventArgs.Empty]); // end with no subscribers
            zeroBoundsPlayer.Seek(1.5);
            await zeroBoundsPlayer.LoadAsync(pngPath); // MediaOpened subscriber is null
            await zeroBoundsPlayer.LoadAsync(txtPath); // MediaOpened subscriber is null
            zeroBoundsPlayer.Stop();
            var partialSizePlayer = new MediaPlayerControl { Width = 100, Height = 0 };
            partialSizePlayer.CaptureFrame().Should().BeNull();

            opened.Should().BeGreaterThanOrEqualTo(4);
            captured.Should().BeGreaterThanOrEqualTo(2);
            volChanged.Should().BeGreaterThan(0);
            posChanged.Should().BeGreaterThan(0);
            stateChanged.Should().BeGreaterThan(0);
        }
        finally
        {
            MediaPlayerControl.TestHttpClientFactory = null;
            win.Close();
            if (File.Exists(pngPath)) File.Delete(pngPath);
            if (File.Exists(txtPath)) File.Delete(txtPath);
        }
    }

    private static Avalonia.Media.Stretch CoreStretchToAvalonia(CoreStretch s) => (Avalonia.Media.Stretch)(int)s;
}
