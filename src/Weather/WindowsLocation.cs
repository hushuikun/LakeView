using System;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Devices.Geolocation;

internal static class WindowsLocation
{
    // Use Windows' built-in split WinMDs without a separate SDK.
    private static Task<T> Read<T>(IAsyncOperation<T> operation)
    {
        var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        operation.Completed = (op, status) => {
            try { result.TrySetResult(op.GetResults()); }
            catch (Exception e) { result.TrySetException(e); }
        };
        return result.Task;
    }

    // Called only by the foreground dialog's button. Never save device coordinates.
    internal static async Task<WeatherCity[]> Nearby()
    {
        var permission = await Read(Geolocator.RequestAccessAsync());
        if (permission != GeolocationAccessStatus.Allowed)
            throw new UnauthorizedAccessException();
        var locator = new Geolocator { DesiredAccuracy = PositionAccuracy.Default };
        var position = await Read(locator.GetGeopositionAsync(TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(20)));
        var point = position.Coordinate.Point.Position;
        return await Task.Run(() => Cities.Nearby(point.Latitude, point.Longitude));
    }
}
