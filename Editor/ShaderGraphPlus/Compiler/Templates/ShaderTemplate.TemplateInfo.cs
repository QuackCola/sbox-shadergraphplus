namespace ShaderGraphPlus;

public static partial class ShaderTemplate
{
	public sealed record TemplateInputPlugInfo( string Name, string Title )
	{
		public TemplateInputPlugInfo( string name ) : this( name, name )
		{
		}
	}

	public sealed record TemplateEntry( string Name, string Path, string Icon )
	{
		internal TemplateEntry( string name, string icon ) : this( name, "", icon )
		{
		}
	}
}
