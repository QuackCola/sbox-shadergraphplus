namespace ShaderGraphPlus.Nodes;

/// <summary>
/// Sample depth texture
/// </summary>
[Title( "Depth" ), Category( "Camera" )]
public sealed class Depth : ShaderNodePlus
{
	[JsonIgnore, Hide, Browsable( false )]
	public override Color NodeTitleColor => ShaderGraphPlusTheme.NodeHeaderColors.GlobalVariableNode;

	[Input( typeof( Vector2 ) ), Hide]
	public NodeInput UV { get; set; }

	[Output( typeof( float ) ), Hide]
	public NodeResult.Func Out => ( GraphCompiler compiler ) =>
	{
		var result = UV.IsValid() ? compiler.Result( UV ).Cast( 2 ) : compiler.ScreenPosition is { } p ? $"{p}.xy" : null;

		return compiler.Input( ResultType.Float, result is null ? null : compiler.Depth( result ), "The depth" );
	};
}

/// <summary>
/// Sample linear depth, which is absolute coordinates away from the camera
/// </summary>
[Title( "Linear Depth" ), Category( "Camera" )]
public sealed class LinearDepth : ShaderNodePlus
{
	[JsonIgnore, Hide, Browsable( false )]
	public override Color NodeTitleColor => ShaderGraphPlusTheme.NodeHeaderColors.GlobalVariableNode;

	[Input( typeof( Vector2 ) ), Hide]
	public NodeInput UV { get; set; }

	[Output( typeof( float ) ), Hide]
	public NodeResult.Func Out => ( GraphCompiler compiler ) =>
	{
		var result = UV.IsValid() ? compiler.Result( UV ).Cast( 2 ) : compiler.ScreenPosition is { } p ? $"{p}.xy" : null;

		return compiler.Input( ResultType.Float, result is null ? null : compiler.LinearDepth( result ), "The linear depth" );
	};
}
