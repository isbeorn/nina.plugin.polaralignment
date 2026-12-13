using FluentAssertions;
using NINA.Astrometry;
using NINA.Core.Enum;
using NINA.Core.Model;
using NINA.Core.Utility;
using NINA.Equipment.Equipment.MyWeatherData;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Image.ImageAnalysis;
using System.Reflection;
using NINA.Image.Interfaces;
using NINA.PlateSolving;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NINA.Plugins.PolarAlignment.Test {
    [TestFixture]
    public class TPAPAReferenceStarTrackingTest {
        private static readonly DateTime ObservationTime = new DateTime(2026, 7, 15, 0, 0, 0, DateTimeKind.Utc);

        [Test]
        public async Task CorrectionFrames_WithoutManualLock_UseCenterWithoutDetection() {
            var fixture = new TrackingFixture();

            await fixture.Update(CreateCoordinates(10, 20));
            fixture.Clock.Advance(TimeSpan.FromSeconds(121));
            await fixture.Update(CreateCoordinates(40, -10));

            fixture.DetectionCallCount.Should().Be(0);
            fixture.ViewModel.ReferenceStar.Should().Be(fixture.ViewModel.Center);
            fixture.ViewModel.ReferenceStarCoordinates.Should().BeNull();
        }

        [Test]
        public async Task CorrectionFrames_WithManualLock_ProjectCoordinateWithoutRedetection() {
            var fixture = new TrackingFixture();
            var lockField = CreateCoordinates(10, 20);
            await fixture.ManualLock(lockField, new Point(2200, 1300));
            var manuallySelectedCoordinates = fixture.ViewModel.ReferenceStarCoordinates;
            var currentField = CreateCoordinates(10, 20.2);

            await fixture.Update(currentField);
            await fixture.Update(currentField);

            fixture.DetectionCallCount.Should().Be(1);
            var expected = manuallySelectedCoordinates.XYProjection(currentField,
                                                                     fixture.ViewModel.Center,
                                                                     fixture.ViewModel.ArcsecPerPix,
                                                                     fixture.ViewModel.ArcsecPerPix,
                                                                     0);
            fixture.ViewModel.ReferenceStar.X.Should().BeApproximately(expected.X, 1e-6);
            fixture.ViewModel.ReferenceStar.Y.Should().BeApproximately(expected.Y, 1e-6);
            fixture.ViewModel.ReferenceStarCoordinates.Should().BeSameAs(manuallySelectedCoordinates);
        }

        [Test]
        public async Task CorrectionFrame_ManualLock_RedetectsAfter120Seconds() {
            var fixture = new TrackingFixture();
            var field = CreateCoordinates(10, 20);
            await fixture.ManualLock(field, new Point(2200, 1300));
            var lockedCoordinates = fixture.ViewModel.ReferenceStarCoordinates;

            fixture.Clock.Advance(TimeSpan.FromSeconds(119));
            await fixture.Update(field);
            fixture.DetectionCallCount.Should().Be(1);

            fixture.Clock.Advance(TimeSpan.FromSeconds(1));
            await fixture.Update(field);
            fixture.DetectionCallCount.Should().Be(2);
            var expectedReference = lockedCoordinates.XYProjection(field,
                                                                    fixture.ViewModel.Center,
                                                                    fixture.ViewModel.ArcsecPerPix,
                                                                    fixture.ViewModel.ArcsecPerPix,
                                                                    0);
            fixture.LastDetectionReference.X.Should().BeApproximately(expectedReference.X, 1e-6);
            fixture.LastDetectionReference.Y.Should().BeApproximately(expectedReference.Y, 1e-6);
        }

        [Test]
        public async Task CorrectionFrame_ManualLock_RedetectsAfterFieldShiftOverHalfDegree() {
            var fixture = new TrackingFixture();
            var lockField = CreateCoordinates(10, 20);
            await fixture.ManualLock(lockField, new Point(2200, 1300));

            await fixture.Update(CreateCoordinates(10, 20.5));
            fixture.DetectionCallCount.Should().Be(1);

            await fixture.Update(CreateCoordinates(10, 20.51));
            fixture.DetectionCallCount.Should().Be(2);
        }

        [Test]
        public async Task CorrectionFrame_ManualLockOutsideImage_RedetectsAtCenterAndKeepsLock() {
            var fixture = new TrackingFixture();
            fixture.SetImageSize(400, 300);
            fixture.ViewModel.ArcsecPerPix = 1;
            var lockField = CreateCoordinates(10, 20);
            await fixture.ManualLock(lockField, fixture.ViewModel.Center);
            var originalCoordinates = fixture.ViewModel.ReferenceStarCoordinates;
            var shiftedField = CreateCoordinates(10, 20.1);

            await fixture.Update(shiftedField);

            fixture.DetectionCallCount.Should().Be(2);
            fixture.LastDetectionReference.Should().Be(fixture.ViewModel.Center);
            fixture.ViewModel.ReferenceStarCoordinates.Should().NotBeNull();
            fixture.ViewModel.ReferenceStarCoordinates.Should().NotBeSameAs(originalCoordinates);

            await fixture.Update(shiftedField);
            fixture.DetectionCallCount.Should().Be(2);
        }

        [Test]
        public async Task ManualRelock_ResetsRedetectionTimeBaseline() {
            var fixture = new TrackingFixture();
            var field = CreateCoordinates(10, 20);
            await fixture.ManualLock(field, new Point(2200, 1300));

            fixture.Clock.Advance(TimeSpan.FromSeconds(119));
            await fixture.ManualLock(field, new Point(2300, 1400));
            fixture.Clock.Advance(TimeSpan.FromSeconds(1));
            await fixture.Update(field);

            fixture.DetectionCallCount.Should().Be(2);
        }

        [Test]
        public async Task SelectNewReferenceStar_UpdatesOverlayWithoutMutatingErrorsOrAutomatedController() {
            var originalUseContinuous = Properties.Settings.Default.UseContinuousErrorEstimator;
            Properties.Settings.Default.UseContinuousErrorEstimator = false;
            try {
                var latitude = Angle.ByDegree(48.0);
                var longitude = Angle.ByDegree(7.0);
                var elevation = 250d;
                var startTime = new DateTime(2024, 10, 1, 21, 0, 0, DateTimeKind.Utc);
                var tickingClock = new MutableCustomDateTime(startTime.AddMinutes(2));
                var refraction = RefractionParameters.GetRefractionParameters();

                var pole = new TopocentricCoordinates(Angle.ByDegree(2.0), Angle.ByDegree(49.0), latitude, longitude, elevation, new FixedTime(startTime));
                var refTopo = new TopocentricCoordinates(Angle.ByDegree(35.0), Angle.ByDegree(55.0), latitude, longitude, elevation, new FixedTime(startTime));
                var axisVec = Vector3.CoordinatesToUnitVector(pole);
                var v3 = Vector3.CoordinatesToUnitVector(refTopo);
                var v2 = Vector3.RotateByRodrigues(v3, axisVec, Angle.ByDegree(30));
                var v1 = Vector3.RotateByRodrigues(v2, axisVec, Angle.ByDegree(30));

                var s1 = v1.ToTopocentric(latitude, longitude, elevation, new FixedTime(startTime)).Transform(Epoch.J2000, refraction.PressureHPa, refraction.Temperature, refraction.RelativeHumidity, refraction.Wavelength);
                var s2 = v2.ToTopocentric(latitude, longitude, elevation, new FixedTime(startTime)).Transform(Epoch.J2000, refraction.PressureHPa, refraction.Temperature, refraction.RelativeHumidity, refraction.Wavelength);
                var s3 = v3.ToTopocentric(latitude, longitude, elevation, new FixedTime(startTime)).Transform(Epoch.J2000, refraction.PressureHPa, refraction.Temperature, refraction.RelativeHumidity, refraction.Wavelength);

                var determination = new PolarErrorDetermination(new PlateSolveResult { Coordinates = s3 },
                                                                new Position(s1, 0, latitude, longitude, elevation, refraction),
                                                                new Position(s2, 0, latitude, longitude, elevation, refraction),
                                                                new Position(s3, 0, latitude, longitude, elevation, refraction),
                                                                latitude,
                                                                longitude,
                                                                elevation,
                                                                refraction,
                                                                true);

                // Simulate a partially adjusted current frame whose Coordinates carry a ticking clock.
                var currentTopo = s3.Transform(latitude, longitude, elevation, refraction.PressureHPa, refraction.Temperature, refraction.RelativeHumidity, refraction.Wavelength, tickingClock.Now);
                var movedVec = Vector3.RotateByRodrigues(Vector3.CoordinatesToUnitVector(currentTopo), new Vector3(0, 0, 1), Angle.ByDegree(1.0));
                var movedEq = movedVec.ToTopocentric(latitude, longitude, elevation, tickingClock).Transform(Epoch.J2000, refraction.PressureHPa, refraction.Temperature, refraction.RelativeHumidity, refraction.Wavelength);
                var currentCoordsWithTickingClock = new Coordinates(Angle.ByDegree(movedEq.RADegrees), Angle.ByDegree(movedEq.Dec), Epoch.J2000, tickingClock);
                var currentFrame = new PlateSolveResult { Coordinates = currentCoordsWithTickingClock };

                var clock = new MutableTimeProvider(new DateTimeOffset(startTime));
                var vm = new TPAPAVM(null,
                                     WeatherMediatorStub.Create(),
                                     (_, p, _, _) => Task.FromResult(new Point(p.X + 3, p.Y - 2)),
                                     clock) {
                    Center = new Point(2000, 1500),
                    ArcsecPerPix = 2,
                    PolarErrorDetermination = determination
                };
                await vm.UpdateDetails(currentFrame, null, CancellationToken.None);

                var azBeforeClick = determination.CurrentMountAxisAzimuthError.Degree;
                var altBeforeClick = determination.CurrentMountAxisAltitudeError.Degree;

                // Record a pending automated move (as if MoveCloser is waiting through settle time).
                var controllerField = typeof(TPAPAVM).GetField("automatedAdjustmentController", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
                var controller = (AutomatedAdjustmentController)controllerField.GetValue(vm)!;
                var plan = controller.CreatePlan();
                controller.NoteSuccessfulExecution(plan);
                var samplesBeforeClick = controller.SampleCount;

                // Advance wall clock and click a reference star without taking a new plate solve.
                tickingClock.Advance(TimeSpan.FromMinutes(15));
                await vm.SelectNewReferenceStar(new Point(2200, 1300), CancellationToken.None);

                vm.ErrorDetail.Origin.Should().Be(vm.ReferenceStar);
                determination.CurrentMountAxisAzimuthError.Degree.Should().Be(azBeforeClick);
                determination.CurrentMountAxisAltitudeError.Degree.Should().Be(altBeforeClick);
                controller.SampleCount.Should().Be(samplesBeforeClick);
            } finally {
                Properties.Settings.Default.UseContinuousErrorEstimator = originalUseContinuous;
            }
        }

        private static Coordinates CreateCoordinates(double rightAscensionDegrees, double declinationDegrees) {
            return new Coordinates(Angle.ByDegree(rightAscensionDegrees),
                                   Angle.ByDegree(declinationDegrees),
                                   Epoch.J2000,
                                   new FixedTime(ObservationTime));
        }

        private sealed class TrackingFixture {
            public TrackingFixture() {
                Clock = new MutableTimeProvider(new DateTimeOffset(ObservationTime));
                ViewModel = new TPAPAVM(null, null, LocateReferenceStar, Clock) {
                    Center = new Point(2000, 1500),
                    ArcsecPerPix = 2
                };
            }

            public TPAPAVM ViewModel { get; }
            public MutableTimeProvider Clock { get; }
            public int DetectionCallCount { get; private set; }
            public Point LastDetectionReference { get; private set; }

            public void SetImageSize(int width, int height) {
                ViewModel.Image = new RenderedImageStub(width, height);
                ViewModel.Center = new Point(width / 2, height / 2);
            }

            public Task Update(Coordinates fieldCenter) {
                return ViewModel.UpdateReferenceStar(new PlateSolveResult() { Coordinates = fieldCenter },
                                                     null,
                                                     CancellationToken.None);
            }

            public Task ManualLock(Coordinates fieldCenter, Point selection) {
                return ViewModel.DetectAndLockReferenceStar(new PlateSolveResult() { Coordinates = fieldCenter },
                                                            selection,
                                                            null,
                                                            CancellationToken.None);
            }

            private Task<Point> LocateReferenceStar(IRenderedImage image,
                                                    Point projectedPoint,
                                                    IProgress<ApplicationStatus> progress,
                                                    CancellationToken token) {
                DetectionCallCount++;
                LastDetectionReference = projectedPoint;
                return Task.FromResult(new Point(projectedPoint.X + 3, projectedPoint.Y - 2));
            }
        }

        private sealed class MutableTimeProvider : TimeProvider {
            private DateTimeOffset utcNow;

            public MutableTimeProvider(DateTimeOffset utcNow) {
                this.utcNow = utcNow;
            }

            public override DateTimeOffset GetUtcNow() => utcNow;

            public void Advance(TimeSpan duration) {
                utcNow += duration;
            }
        }

        private sealed class RenderedImageStub : IRenderedImage {
            public RenderedImageStub(int width, int height) {
                Image = BitmapSource.Create(width,
                                            height,
                                            96,
                                            96,
                                            PixelFormats.Gray8,
                                            null,
                                            new byte[width * height],
                                            width);
                Image.Freeze();
            }

            public IImageData RawImageData => throw new NotSupportedException();
            public BitmapSource OriginalImage => Image;
            public BitmapSource Image { get; }

            public IDebayeredImage Debayer(bool saveColorChannels = false, bool saveLumChannel = false, SensorType bayerPattern = SensorType.RGGB) => throw new NotSupportedException();
            public IRenderedImage ReRender() => throw new NotSupportedException();
            public Task<IRenderedImage> Stretch(double factor, double blackClipping, bool unlinked) => throw new NotSupportedException();
            public Task<IRenderedImage> DetectStars(bool annotateImage,
                                                    StarSensitivityEnum sensitivity,
                                                    NoiseReductionEnum noiseReduction,
                                                    CancellationToken cancelToken = default,
                                                    IProgress<ApplicationStatus> progress = default!) => throw new NotSupportedException();
            public Task<BitmapSource> GetThumbnail() => throw new NotSupportedException();
            public void UpdateAnalysis(StarDetectionParams p, StarDetectionResult result) => throw new NotSupportedException();
        }

        private sealed class FixedTime : ICustomDateTime {
            private readonly DateTime time;

            public FixedTime(DateTime time) {
                this.time = time;
            }

            public DateTime Now => time;
            public DateTime UtcNow => time;
        }

        private sealed class MutableCustomDateTime : ICustomDateTime {
            private DateTime time;

            public MutableCustomDateTime(DateTime time) {
                this.time = time;
            }

            public DateTime Now => time;
            public DateTime UtcNow => time;

            public void Advance(TimeSpan duration) {
                time = time.Add(duration);
            }
        }

        private class WeatherMediatorStub : DispatchProxy {
            public static IWeatherDataMediator Create() => Create<IWeatherDataMediator, WeatherMediatorStub>();

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) {
                if (targetMethod?.Name == nameof(IWeatherDataMediator.GetInfo)) {
                    return new WeatherDataInfo { Connected = false };
                }
                return null;
            }
        }
    }
}
