namespace AlKobri.Host;

public static class BgStatus
{
	public const byte Ok = 0;

	public const byte BadFrame = 1;

	public const byte BadPath = 2;

	public const byte NotFound = 3;

	public const byte Exists = 4;

	public const byte Conflict = 5;

	public const byte TooLarge = 6;

	public const byte HashMismatch = 7;

	public const byte Disabled = 8;

	public const byte UnknownOp = 9;

	public const byte IoError = 10;

	public const byte Busy = 11;

	public static string Name(byte s)
	{
		return s switch
		{
			0 => "OK", 
			1 => "BAD_FRAME", 
			2 => "BAD_PATH", 
			3 => "NOT_FOUND", 
			4 => "EXISTS", 
			5 => "CONFLICT", 
			6 => "TOO_LARGE", 
			7 => "HASH_MISMATCH", 
			8 => "DISABLED", 
			9 => "UNKNOWN_OP", 
			10 => "IO_ERROR", 
			11 => "BUSY", 
			_ => "#" + s, 
		};
	}
}
