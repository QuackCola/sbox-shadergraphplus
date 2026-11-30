
namespace ShaderGraphPlus.Nodes;

/// <summary>
/// Returns the tangent view vector, which is the direction from the camera to the position in tangent space.
/// </summary>
[Title( "Tangent View Vector" ), Category( "Utility" ), Icon( "visibility" )]
public sealed class TangentViewVectorNode : ShaderNodePlus
{
	[JsonIgnore, Hide, Browsable( false )]
	public override Color NodeTitleColor => ShaderGraphPlusTheme.NodeHeaderColors.FunctionNode;

	[Title( "Position" ), Hide]
	[Input( typeof( Vector3 ) )]
	public NodeInput WorldSpacePosition { get; set; }

	[Title( "Normal" ), Hide]
	[Input( typeof( Vector3 ) )]
	public NodeInput WorldNormal { get; set; }

	[Title( "World Tangent U" ), Hide]
	[Input( typeof( Vector3 ) )]
	public NodeInput TangentUWs { get; set; }

	[Title( "World Tangent V" ), Hide]
	[Input( typeof( Vector3 ) )]
	public NodeInput TangentVWs { get; set; }

	public TangentViewVectorNode()
	{
		ExpandSize = new Vector2( 32, 0 );
	}

	[Output( typeof( Vector3 ) )]
	[Hide]
	public NodeResult.Func Result => ( GraphCompiler compiler ) =>
	{
		if ( compiler.Graph.Domain is ShaderDomain.PostProcess )
		{
			return NodeResult.Error( $"You cannot use `{DisplayInfo.Name}` nodes with post-processing shaders." );
		}

		var worldPosition = compiler.Result( WorldSpacePosition );
		var worldNormal = compiler.Result( WorldNormal );
		var tangentUws = compiler.Result( TangentUWs );
		var tangentVws = compiler.Result( TangentVWs );

		var result = compiler.ResultHLSLFunction( "GetTangentViewVector",
				$"{(worldPosition.IsValid ? worldPosition : compiler.WorldPosition )}",
				$"{(worldNormal.IsValid ? worldNormal : compiler.WorldNormal )}",
				$"{(tangentUws.IsValid ? tangentUws : compiler.WorldTangentU )}",
				$"{(tangentVws.IsValid ? tangentVws : compiler.WorldTangentV )}"
		);

		return new NodeResult( ResultType.Vector3, $"{result}" );
	};
}
