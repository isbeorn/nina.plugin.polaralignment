using FluentAssertions;
using NINA.Astrometry;
using NINA.Core.Model;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility.WindowService;
using NINA.Equipment.Equipment.MyDome;
using NINA.Equipment.Equipment.MyTelescope;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Image.Interfaces;
using NINA.PlateSolving.Interfaces;
using NINA.Plugin.Interfaces;
using NINA.Profile.Interfaces;
using NUnit.Framework;
using System.Reflection;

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

        private static Instructions.PolarAlignment CreatePolarAlignment(ITelescopeMediator telescopeMediator, IImagingMediator imagingMediator) {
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
                handlers[nameof(IPlateSolveSettings.Binning)] = _ => (short)1;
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
            return new Instructions.PolarAlignment(profileService,
                                                   Stub.For<ICameraMediator>(),
                                                   imagingMediator,
                                                   Stub.For<IFilterWheelMediator>(),
                                                   telescopeMediator,
                                                   Stub.For<IPlateSolverFactory>(),
                                                   domeMediator,
                                                   Stub.For<IWeatherDataMediator>(),
                                                   Stub.For<IWindowService>(),
                                                   Stub.For<IMessageBroker>(),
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
    }
}
