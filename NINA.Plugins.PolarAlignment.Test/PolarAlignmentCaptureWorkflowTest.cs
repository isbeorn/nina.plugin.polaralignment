using FluentAssertions;
using NINA.Astrometry;
using NINA.Core.Model;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility.WindowService;
using NINA.Equipment.Equipment.MyDome;
using NINA.Equipment.Equipment.MyTelescope;
using NINA.Equipment.Equipment.MyWeatherData;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Image.Interfaces;
using NINA.PlateSolving;
using NINA.PlateSolving.Interfaces;
using NINA.Plugin.Interfaces;
using NINA.Profile.Interfaces;
using NUnit.Framework;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NINA.Plugins.PolarAlignment.Test {
    [TestFixture]
    public class PolarAlignmentCaptureWorkflowTest {
        [Test]
        public async Task Execute_StartFromCurrentPosition_EnablesSiderealTrackingBeforeFirstCapture() {
            using var cts = new CancellationTokenSource();
            var trackingEnabledBeforeFirstCapture = false;
            var trackingModeSetBeforeFirstCapture = false;
            var captureCalled = false;

            var telescopeMediator = Stub.For<ITelescopeMediator>(handlers => {
                handlers[nameof(ITelescopeMediator.GetInfo)] = _ => new TelescopeInfo { Connected = true, CanMovePrimaryAxis = true };
                handlers[nameof(ITelescopeMediator.GetCurrentPosition)] = _ => new Coordinates(Angle.ByDegree(100), Angle.ByDegree(45), Epoch.J2000);
                handlers[nameof(ITelescopeMediator.SetTrackingMode)] = args => {
                    if (!captureCalled && args.Length > 0 && Equals(args[0], TrackingMode.Sidereal)) {
                        trackingModeSetBeforeFirstCapture = true;
                    }
                    return null;
                };
                handlers[nameof(ITelescopeMediator.SetTrackingEnabled)] = args => {
                    if (!captureCalled && args.Length > 0 && Equals(args[0], true)) {
                        trackingEnabledBeforeFirstCapture = true;
                    }
                    return true;
                };
            });

            var imagingMediator = Stub.For<IImagingMediator>(handlers => {
                handlers[nameof(IImagingMediator.CaptureAndPrepareImage)] = _ => {
                    captureCalled = true;
                    cts.Cancel();
                    return Task.FromCanceled<IRenderedImage>(cts.Token);
                };
            });

            var polarAlignment = CreatePolarAlignment(telescopeMediator, imagingMediator);
            polarAlignment.ManualMode = false;
            polarAlignment.StartFromCurrentPosition = true;

            var act = async () => await polarAlignment.Execute(new Progress<ApplicationStatus>(), cts.Token);
            await act.Should().ThrowAsync<OperationCanceledException>();

            captureCalled.Should().BeTrue();
            trackingModeSetBeforeFirstCapture.Should().BeTrue("sidereal tracking mode must be set before point 1 capture");
            trackingEnabledBeforeFirstCapture.Should().BeTrue("tracking must be enabled before point 1 capture when starting from current position");
        }

        [Test]
        public async Task Execute_SubscribesOnlyWhileRunning() {
            using var cts = new CancellationTokenSource();
            var topics = new List<string>();
            var subscribers = new List<object>();
            var windowHandlers = new List<object>();
            var topicsWhileRunning = Array.Empty<string>();
            var windowHandlersWhileRunning = 0;
            var messageBroker = Stub.For<IMessageBroker>(handlers => {
                handlers[nameof(IMessageBroker.Subscribe)] = args => {
                    topics.Add((string)args[0]!);
                    subscribers.Add(args[1]!);
                    return null;
                };
                handlers[nameof(IMessageBroker.Unsubscribe)] = args => {
                    topics.Remove((string)args[0]!);
                    subscribers.Remove(args[1]!);
                    return null;
                };
            });
            var windowService = Stub.For<IWindowService>(handlers => {
                handlers["add_OnClosed"] = args => {
                    windowHandlers.Add(args[0]!);
                    return null;
                };
                handlers["remove_OnClosed"] = args => {
                    windowHandlers.Remove(args[0]!);
                    return null;
                };
            });
            var telescopeMediator = Stub.For<ITelescopeMediator>(handlers => {
                handlers[nameof(ITelescopeMediator.GetInfo)] = _ => new TelescopeInfo { Connected = true, CanMovePrimaryAxis = true };
                handlers[nameof(ITelescopeMediator.GetCurrentPosition)] = _ => new Coordinates(Angle.ByDegree(100), Angle.ByDegree(45), Epoch.J2000);
            });
            var imagingMediator = Stub.For<IImagingMediator>(handlers => {
                handlers[nameof(IImagingMediator.CaptureAndPrepareImage)] = _ => {
                    topicsWhileRunning = topics.ToArray();
                    windowHandlersWhileRunning = windowHandlers.Count;
                    cts.Cancel();
                    return Task.FromCanceled<IRenderedImage>(cts.Token);
                };
            });

            var polarAlignment = CreatePolarAlignment(telescopeMediator, imagingMediator, windowService: windowService, messageBroker: messageBroker);
            polarAlignment.StartFromCurrentPosition = true;
            polarAlignment.Clone();
            subscribers.Should().BeEmpty("an instruction that never runs must not be kept by the message broker");

            var act = async () => await polarAlignment.Execute(new Progress<ApplicationStatus>(), cts.Token);
            await act.Should().ThrowAsync<OperationCanceledException>();

            topicsWhileRunning.Should().BeEquivalentTo("PolarAlignmentPlugin_PolarAlignment_ResumeAlignment", "PolarAlignmentPlugin_PolarAlignment_PauseAlignment");
            windowHandlersWhileRunning.Should().Be(1);
            subscribers.Should().BeEmpty();
            windowHandlers.Should().BeEmpty();
        }

        [Test]
        public void Clone_WhenBinningIsNull_PopulatesCloneBinningFromProfile() {
            var polarAlignment = CreatePolarAlignment(Stub.For<ITelescopeMediator>(), Stub.For<IImagingMediator>(), profileBinning: 2);
            polarAlignment.Binning = null;

            var clone = (Instructions.PolarAlignment)polarAlignment.Clone();

            clone.Binning.Should().NotBeNull();
            clone.Binning.X.Should().Be(2);
            clone.Binning.Y.Should().Be(2);
        }

        [Test]
        public async Task Execute_WhenBinningIsNull_ComputesArcsecPerPixelUsingCameraPixelSize() {
            using var cts = new CancellationTokenSource();
            var startTime = new DateTime(2024, 10, 1, 21, 0, 0, DateTimeKind.Utc);
            var latitude = Angle.ByDegree(48.0);
            var longitude = Angle.ByDegree(7.0);
            var elevation = 250d;
            var refraction = RefractionParameters.GetRefractionParameters();
            var axis = Vector3.CoordinatesToUnitVector(new TopocentricCoordinates(Angle.ByDegree(1.0), Angle.ByDegree(49.0), latitude, longitude, elevation, new FixedTime(startTime)));
            var v1 = Vector3.CoordinatesToUnitVector(new TopocentricCoordinates(Angle.ByDegree(35.0), Angle.ByDegree(55.0), latitude, longitude, elevation, new FixedTime(startTime)));
            var v2 = Vector3.RotateByRodrigues(v1, axis, Angle.ByDegree(-20));
            var v3 = Vector3.RotateByRodrigues(v2, axis, Angle.ByDegree(-20));
            var solves = new[] {
                v1.ToTopocentric(latitude, longitude, elevation, new FixedTime(startTime)).Transform(Epoch.J2000, refraction.PressureHPa, refraction.Temperature, refraction.RelativeHumidity, refraction.Wavelength),
                v2.ToTopocentric(latitude, longitude, elevation, new FixedTime(startTime)).Transform(Epoch.J2000, refraction.PressureHPa, refraction.Temperature, refraction.RelativeHumidity, refraction.Wavelength),
                v3.ToTopocentric(latitude, longitude, elevation, new FixedTime(startTime)).Transform(Epoch.J2000, refraction.PressureHPa, refraction.Temperature, refraction.RelativeHumidity, refraction.Wavelength),
            };
            var solveIndex = 0;
            var bitmap = BitmapSource.Create(100, 100, 96, 96, PixelFormats.Gray8, null, new byte[10000], 100);
            bitmap.Freeze();
            var renderedImage = Stub.For<IRenderedImage>(handlers => {
                handlers[nameof(IRenderedImage.Image)] = _ => bitmap;
            });

            var imagingMediator = Stub.For<IImagingMediator>(handlers => {
                handlers[nameof(IImagingMediator.CaptureAndPrepareImage)] = _ => {
                    if (solveIndex >= 3) {
                        cts.Cancel();
                        return Task.FromCanceled<IRenderedImage>(cts.Token);
                    }
                    return Task.FromResult(renderedImage);
                };
            });
            var imageSolver = Stub.For<IImageSolver>(handlers => {
                handlers[nameof(IImageSolver.Solve)] = _ => {
                    var idx = Math.Min(solveIndex++, solves.Length - 1);
                    return Task.FromResult(new PlateSolveResult { Success = true, Coordinates = solves[idx] });
                };
            });
            var plateSolverFactory = Stub.For<IPlateSolverFactory>(handlers => {
                handlers[nameof(IPlateSolverFactory.GetImageSolver)] = _ => imageSolver;
            });

            var mountRa = 100.0;
            var connectedTelescope = Stub.For<ITelescopeMediator>(handlers => {
                handlers[nameof(ITelescopeMediator.GetInfo)] = _ => new TelescopeInfo {
                    Connected = true,
                    CanMovePrimaryAxis = true,
                    PrimaryAxisRates = new List<(double, double)> { (0.0, 5.0) },
                    Declination = 45.0
                };
                handlers[nameof(ITelescopeMediator.GetCurrentPosition)] = _ => new Coordinates(Angle.ByDegree(mountRa), Angle.ByDegree(45.0), Epoch.J2000);
                handlers[nameof(ITelescopeMediator.MoveAxis)] = args => {
                    if (args.Length > 1 && args[1] is double rate && Math.Abs(rate) > 0) {
                        mountRa += 15.0;
                    }
                    return null;
                };
            });
            var polarAlignment = CreatePolarAlignment(connectedTelescope, imagingMediator, plateSolverFactory: plateSolverFactory);
            polarAlignment.ManualMode = false;
            polarAlignment.StartFromCurrentPosition = true;
            polarAlignment.TargetDistance = 10;
            polarAlignment.Binning = null;

            var act = async () => await polarAlignment.Execute(new Progress<ApplicationStatus>(), cts.Token);
            await act.Should().ThrowAsync<OperationCanceledException>();

            var expectedArcsecPerPix = AstroUtil.ArcsecPerPixel(3.76, 500.0);
            polarAlignment.TPAPAVM.ArcsecPerPix.Should().BeApproximately(expectedArcsecPerPix, 1e-6);
        }

        [Test]
        public async Task MoveToNextPoint_WhenMinimumSupportedRateExceedsMoveRate_UsesSmallestSupportedRateInsteadOfZero() {
            var mountRa = 100.0;
            var commandedRates = new List<double>();
            var telescopeMediator = Stub.For<ITelescopeMediator>(handlers => {
                handlers[nameof(ITelescopeMediator.GetInfo)] = _ => new TelescopeInfo {
                    Connected = true,
                    CanMovePrimaryAxis = true,
                    PrimaryAxisRates = new List<(double, double)> { (4.0, 8.0) }
                };
                handlers[nameof(ITelescopeMediator.GetCurrentPosition)] = _ => new Coordinates(Angle.ByDegree(mountRa), Angle.ByDegree(45.0), Epoch.J2000);
                handlers[nameof(ITelescopeMediator.MoveAxis)] = args => {
                    if (args.Length > 1 && args[1] is double r) {
                        commandedRates.Add(r);
                        if (Math.Abs(r) > 0) {
                            mountRa += 15.0;
                        }
                    }
                    return null;
                };
            });

            var polarAlignment = CreatePolarAlignment(telescopeMediator, Stub.For<IImagingMediator>());
            polarAlignment.EastDirection = true;
            var moveToNextPoint = typeof(Instructions.PolarAlignment).GetMethod("MoveToNextPoint", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var task = (Task)moveToNextPoint.Invoke(polarAlignment, new object[] { 10.0, 3.0, new Progress<ApplicationStatus>(), CancellationToken.None })!;
            await task;

            commandedRates.Should().Contain(4.0);
            commandedRates.Last().Should().Be(0.0);
        }

        [Test]
        public async Task MoveToNextPoint_WhenPrimaryAxisRatesEmpty_FallsBackToRequestedRateInsteadOfThrowing() {
            var mountRa = 100.0;
            var commandedRates = new List<double>();
            var telescopeMediator = Stub.For<ITelescopeMediator>(handlers => {
                handlers[nameof(ITelescopeMediator.GetInfo)] = _ => new TelescopeInfo {
                    Connected = true,
                    CanMovePrimaryAxis = true,
                    PrimaryAxisRates = new List<(double, double)>()
                };
                handlers[nameof(ITelescopeMediator.GetCurrentPosition)] = _ => new Coordinates(Angle.ByDegree(mountRa), Angle.ByDegree(45.0), Epoch.J2000);
                handlers[nameof(ITelescopeMediator.MoveAxis)] = args => {
                    if (args.Length > 1 && args[1] is double r) {
                        commandedRates.Add(r);
                        if (Math.Abs(r) > 0) {
                            mountRa += 15.0;
                        }
                    }
                    return null;
                };
            });

            var polarAlignment = CreatePolarAlignment(telescopeMediator, Stub.For<IImagingMediator>());
            polarAlignment.EastDirection = true;
            var moveToNextPoint = typeof(Instructions.PolarAlignment).GetMethod("MoveToNextPoint", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var task = (Task)moveToNextPoint.Invoke(polarAlignment, new object[] { 10.0, 3.0, new Progress<ApplicationStatus>(), CancellationToken.None })!;
            await task;

            commandedRates.Should().Contain(3.0);
            commandedRates.Last().Should().Be(0.0);
        }

        private static Instructions.PolarAlignment CreatePolarAlignment(ITelescopeMediator telescopeMediator,
                                                                        IImagingMediator imagingMediator,
                                                                        IPlateSolverFactory? plateSolverFactory = null,
                                                                        short profileBinning = 1,
                                                                        IWindowService? windowService = null,
                                                                        IMessageBroker? messageBroker = null) {
            var astrometrySettings = Stub.For<IAstrometrySettings>(handlers => {
                handlers[nameof(IAstrometrySettings.Latitude)] = _ => 48d;
                handlers[nameof(IAstrometrySettings.Longitude)] = _ => 7d;
                handlers[nameof(IAstrometrySettings.Elevation)] = _ => 250d;
            });
            var cameraSettings = Stub.For<ICameraSettings>(handlers => {
                handlers[nameof(ICameraSettings.PixelSize)] = _ => 3.76d;
            });
            var telescopeSettings = Stub.For<ITelescopeSettings>(handlers => {
                handlers[nameof(ITelescopeSettings.FocalLength)] = _ => 500d;
                handlers[nameof(ITelescopeSettings.SettleTime)] = _ => 0;
            });
            var plateSolveSettings = Stub.For<IPlateSolveSettings>(handlers => {
                handlers[nameof(IPlateSolveSettings.Binning)] = _ => profileBinning;
                handlers[nameof(IPlateSolveSettings.ExposureTime)] = _ => 1d;
                handlers[nameof(IPlateSolveSettings.DownSampleFactor)] = _ => 1;
                handlers[nameof(IPlateSolveSettings.MaxObjects)] = _ => 500;
            });
            var profile = Stub.For<IProfile>(handlers => {
                handlers[nameof(IProfile.AstrometrySettings)] = _ => astrometrySettings;
                handlers[nameof(IProfile.CameraSettings)] = _ => cameraSettings;
                handlers[nameof(IProfile.TelescopeSettings)] = _ => telescopeSettings;
                handlers[nameof(IProfile.PlateSolveSettings)] = _ => plateSolveSettings;
            });
            var profileService = Stub.For<IProfileService>(handlers => {
                handlers[nameof(IProfileService.ActiveProfile)] = _ => profile;
            });

            var domeMediator = Stub.For<IDomeMediator>(handlers => {
                handlers[nameof(IDomeMediator.GetInfo)] = _ => new DomeInfo { Connected = false };
            });
            var weatherMediator = Stub.For<IWeatherDataMediator>(handlers => {
                handlers[nameof(IWeatherDataMediator.GetInfo)] = _ => new WeatherDataInfo { Connected = false };
            });
            return new Instructions.PolarAlignment(profileService,
                                                   Stub.For<ICameraMediator>(),
                                                   imagingMediator,
                                                   Stub.For<IFilterWheelMediator>(),
                                                   telescopeMediator,
                                                   plateSolverFactory ?? Stub.For<IPlateSolverFactory>(),
                                                   domeMediator,
                                                   weatherMediator,
                                                   windowService ?? Stub.For<IWindowService>(),
                                                   messageBroker ?? Stub.For<IMessageBroker>(),
                                                   Stub.For<IGuiderMediator>()) {
                Binning = new BinningMode(1, 1),
                SearchRadius = 30
            };
        }

        private static class Stub {
            public static T For<T>(Action<Dictionary<string, Func<object?[], object?>>>? configure = null) where T : class {
                return StubProxy<T>.For(configure);
            }
        }

        private class StubProxy<T> : DispatchProxy where T : class {
            public Dictionary<string, Func<object?[], object?>> Handlers { get; } = new Dictionary<string, Func<object?[], object?>>();

            public static T For(Action<Dictionary<string, Func<object?[], object?>>>? configure = null) {
                var proxy = Create<T, StubProxy<T>>();
                configure?.Invoke(((StubProxy<T>)(object)proxy).Handlers);
                return proxy;
            }

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) {
                if (targetMethod == null) { return null; }
                var key = targetMethod.Name;
                if (key.StartsWith("get_", StringComparison.Ordinal)) { key = key.Substring(4); }
                if (Handlers.TryGetValue(key, out var handler)) { return handler(args ?? Array.Empty<object?>()); }
                return DefaultValue(targetMethod.ReturnType);
            }

            private static object? DefaultValue(Type type) {
                if (type == typeof(void)) { return null; }
                if (type == typeof(string)) { return string.Empty; }
                if (type == typeof(Task)) { return Task.CompletedTask; }
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>)) {
                    var resultType = type.GetGenericArguments()[0];
                    var fromResult = typeof(Task).GetMethods().Single(m => m.Name == nameof(Task.FromResult) && m.IsGenericMethod).MakeGenericMethod(resultType);
                    return fromResult.Invoke(null, new[] { DefaultValue(resultType) });
                }
                if (type.IsValueType) { return Activator.CreateInstance(type); }
                if (type.IsInterface) {
                    var factory = typeof(StubProxy<>).MakeGenericType(type).GetMethod(nameof(For), BindingFlags.Public | BindingFlags.Static)!;
                    return factory.Invoke(null, new object?[] { null });
                }
                return null;
            }
        }

        private sealed class FixedTime : NINA.Core.Utility.ICustomDateTime {
            private readonly DateTime time;

            public FixedTime(DateTime time) {
                this.time = time;
            }

            public DateTime Now => time;
            public DateTime UtcNow => time;
        }
    }
}
