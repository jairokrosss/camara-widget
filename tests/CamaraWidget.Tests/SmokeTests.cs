using CamaraWidget.Models;
using CamaraWidget.Services;
using Xunit;

namespace CamaraWidget.Tests;

public sealed class SmokeTests
{
    [Theory]
    [InlineData("rtsp://camera.example/stream")]
    [InlineData("rtsps://camera.example/stream")]
    [InlineData("http://camera.example/video.mjpg")]
    [InlineData("https://camera.example/hls/live.m3u8")]
    public void AcceptsSupportedCameraSchemes(string url)
    {
        Assert.True(SettingsService.IsSupportedUrl(url));
    }

    [Theory]
    [InlineData("")]
    [InlineData("camera/stream")]
    [InlineData("ftp://camera.example/stream")]
    [InlineData("file:///C:/video.mp4")]
    public void RejectsUnsupportedCameraSchemes(string url)
    {
        Assert.False(SettingsService.IsSupportedUrl(url));
    }

    [Fact]
    public void CameraDefaultsAreLocalAndMuted()
    {
        var camera = new CameraConfig();

        Assert.Equal("Cámara", camera.Name);
        Assert.True(camera.IsVisible);
        Assert.True(camera.IsMuted);
        Assert.Equal(16d / 9d, camera.AspectRatio);
    }
}
