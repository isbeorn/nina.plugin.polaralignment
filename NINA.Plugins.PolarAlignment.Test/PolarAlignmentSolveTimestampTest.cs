using FluentAssertions;
using NINA.Astrometry;
using NINA.Core.Model;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility.WindowService;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.PlateSolving;
using NINA.PlateSolving.Interfaces;
using NINA.Plugin.Interfaces;
using NINA.Profile.Interfaces;
using NUnit.Framework;
using System.Reflection;

namespace NINA.Plugins.PolarAlignment.Test {
    [TestFixture]
    public class PolarAlignmentSolveTimestampTest {
        [Test]
        public async Task Solve_FreezesCoordinatesTimestampToExposureMidPoint() {
            var expectedMidPoint = new DateTime(2025, 5, 1, 22, 15, 30, DateTimeKind.Utc);
            var metaData = new ImageMetaData();
            metaData.Image.ExposureStart = expectedMidPoint.AddSeconds(-5);
            metaData.Image.ExposureMidPoint = expectedMidPoint;
            metaData.Image.ExposureTime = 10.0;

            var solved = await RunSolveWithMetadata(metaData, solverDelayMs: 50);

            solved.Success.Should().BeTrue();
            solved.Coordinates.RADegrees.Should().BeApproximately(120.0, 1e-9);
            solved.Coordinates.Dec.Should().BeApproximately(45.0, 1e-9);
            solved.Coordinates.Epoch.Should().Be(Epoch.J2000);
            var t1 = solved.Coordinates.DateTime.UtcNow;
            await Task.Delay(30);
            var t2 = solved.Coordinates.DateTime.UtcNow;
            t1.Should().Be(expectedMidPoint);
            t2.Should().Be(t1);
        }

        [Test]
        public async Task Solve_FallsBackToExposureStartPlusHalfExposureWhenMidPointMissing() {
            var exposureStart = new DateTime(2025, 5, 1, 22, 15, 0, DateTimeKind.Utc);
            var metaData = new ImageMetaData();
            metaData.Image.ExposureStart = exposureStart;
            metaData.Image.ExposureTime = 8.0;

            var solved = await RunSolveWithMetadata(metaData, solverDelayMs: 50);

            solved.Success.Should().BeTrue();
            solved.Coordinates.DateTime.UtcNow.Should().Be(exposureStart.AddSeconds(4.0));
        }

        [Test]
        public async Task Solve_ExcludesSolverDurationWhenExposureMetadataMissing() {
            var metaData = new ImageMetaData();
            var beforeCapture = DateTime.UtcNow;
            var solved = await RunSolveWithMetadata(metaData, solverDelayMs: 250, exposureSeconds: 4.0);
            var afterSolve = DateTime.UtcNow;

            solved.Success.Should().BeTrue();
            var t1 = solved.Coordinates.DateTime.UtcNow;
            await Task.Delay(30);
            var t2 = solved.Coordinates.DateTime.UtcNow;
            t2.Should().Be(t1);
            // Timestamp must be anchored to capture completion minus half exposure (not after the 250 ms solve).
            t1.Should().BeOnOrAfter(beforeCapture.AddSeconds(-2.5));
            t1.Should().BeBefore(afterSolve.AddSeconds(-2.1));
        }

        private static async Task<PlateSolveResult> RunSolveWithMetadata(ImageMetaData metaData, int solverDelayMs, double exposureSeconds = 1.0) {
            var rawImageData = Stub.For<IImageData>(handlers => {
                handlers[nameof(IImageData.MetaData)] = _ => metaData;
            });
            var renderedImage = Stub.For<IRenderedImage>(handlers => {
                handlers[nameof(IRenderedImage.RawImageData)] = _ => rawImageData;
            });
            var imageSolver = Stub.For<IImageSolver>(handlers => {
                handlers[nameof(IImageSolver.Solve)] = _ => SolveWithLiveClockAsync(solverDelayMs);
            });
            var plateSolver = Stub.For<IPlateSolver>();
            var plateSolverFactory = Stub.For<IPlateSolverFactory>(handlers => {
                handlers[nameof(IPlateSolverFactory.GetPlateSolver)] = _ => plateSolver;
                handlers[nameof(IPlateSolverFactory.GetImageSolver)] = _ => imageSolver;
            });
            var imagingMediator = Stub.For<IImagingMediator>(handlers => {
                handlers[nameof(IImagingMediator.CaptureAndPrepareImage)] = _ => Task.FromResult(renderedImage);
            });

            var polarAlignment = CreatePolarAlignment(imagingMediator, plateSolverFactory, exposureSeconds);
            var solve = typeof(Instructions.PolarAlignment).GetMethod("Solve", BindingFlags.Instance | BindingFlags.NonPublic)!;
            return await (Task<PlateSolveResult>)solve.Invoke(polarAlignment,
                                                              new object[] {
                                                                  polarAlignment.TPAPAVM,
                                                                  0d,
                                                                  new Progress<ApplicationStatus>(),
                                                                  CancellationToken.None
                                                              })!;
        }

        private static async Task<PlateSolveResult> SolveWithLiveClockAsync(int delayMs) {
            if (delayMs > 0) {
                await Task.Delay(delayMs);
            }
            return new PlateSolveResult {
                Success = true,
                Coordinates = new Coordinates(Angle.ByDegree(120.0), Angle.ByDegree(45.0), Epoch.J2000)
            };
        }

        private static Instructions.PolarAlignment CreatePolarAlignment(IImagingMediator imagingMediator, IPlateSolverFactory plateSolverFactory, double exposureSeconds) {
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
            });
            var plateSolveSettings = Stub.For<IPlateSolveSettings>(handlers => {
                handlers[nameof(IPlateSolveSettings.Binning)] = _ => (short)1;
                handlers[nameof(IPlateSolveSettings.ExposureTime)] = _ => exposureSeconds;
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

            return new Instructions.PolarAlignment(profileService,
                                                   Stub.For<ICameraMediator>(),
                                                   imagingMediator,
                                                   Stub.For<IFilterWheelMediator>(),
                                                   Stub.For<ITelescopeMediator>(),
                                                   plateSolverFactory,
                                                   Stub.For<IDomeMediator>(),
                                                   Stub.For<IWeatherDataMediator>(),
                                                   Stub.For<IWindowService>(),
                                                   Stub.For<IMessageBroker>(),
                                                   Stub.For<IGuiderMediator>()) {
                Binning = new BinningMode(1, 1),
                SearchRadius = 30,
                ExposureTime = exposureSeconds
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
    }
}
