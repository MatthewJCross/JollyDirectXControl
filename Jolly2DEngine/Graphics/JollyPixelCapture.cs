namespace Jolly2DEngine.Graphics;

/// <summary>Top-down, tightly packed RGBA8 pixels from the most recently rendered offscreen target.</summary>
public sealed record JollyPixelCapture(int Width, int Height, byte[] RgbaPixels);
