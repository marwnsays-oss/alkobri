using System.Collections.Generic;

namespace AlKobri.Host;

public sealed class ScreenFrameCaptureResult
{
	public uint FrameId;

	public int OriginX;

	public int OriginY;

	public ushort Width;

	public ushort Height;

	public ushort DpiPercent;

	public ushort CursorX;

	public ushort CursorY;

	public bool DimensionsChanged;

	public List<ScreenTileRecord> ChangedTiles;
}
