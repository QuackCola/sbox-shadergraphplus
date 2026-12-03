namespace ShaderGraphPlus;

public static partial class ShaderTemplate
{
	public enum TemplateInputPlugType
	{
		[Icon( "check_box" )]
		Bool,
		[Icon( "looks_one" )]
		Int,
		[Icon( "looks_one" )]
		Float,
		[Title( "Float2" ), Icon( "looks_two" )]
		Vector2,
		[Title( "Float3" ), Icon( "looks_3" )]
		Vector3,
		[Title( "Float4" ), Icon( "looks_4" )]
		Vector4,
		[Title( "Color" ), Icon( "palette" )]
		Color,
	}

	public sealed record TemplateInputPlugInfo( TemplateInputPlugType Plugtype, string Name, string FriendlyName, GraphCompiler.ShaderStage Stage )
	{
		public TemplateInputPlugInfo( TemplateInputPlugType plugtype, string name, GraphCompiler.ShaderStage stage ) : this( plugtype, name, name, stage )
		{
		}
	}

	public sealed record TemplateEntry( string Name, string Path, string Icon )
	{
		internal TemplateEntry( string name, string icon ) : this( name, "", icon )
		{
		}
	}

	internal static Dictionary<string, TemplateEntry> BuiltInTemplateEntries => new()
	{
		{ "Surface", new ( "Surface", "view_in_ar" ) },
		{ "Sky", new ( "Sky", "nights_stay" ) },
		{ "PostProcess", new ( "PostProcess", "desktop_windows" ) },
	};
}
