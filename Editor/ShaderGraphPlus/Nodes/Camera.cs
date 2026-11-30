
namespace ShaderGraphPlus.Nodes;

/// <summary>
/// Camera position and shit
/// </summary>
[Title( "Camera" ), Category( "Variables" ), Icon( "photo_camera" )]
public sealed class Camera : ShaderNodePlus
{
	[JsonIgnore, Hide, Browsable( false )]
	public override Color NodeTitleColor => ShaderGraphPlusTheme.NodeHeaderColors.GlobalVariableNode;

	/// <summary>
	/// Camera position in world space
	/// </summary>
	[Output( typeof( Vector3 ) ), Title( "Position" )]
	[Hide]
	public static NodeResult.Func WorldPosition => ( GraphCompiler compiler ) => new( ResultType.Vector3, compiler.CameraPosition );

	/// <summary>
	/// Camera direction in world space
	/// </summary>
	[Output( typeof( Vector3 ) )]
	[Hide]
	public static NodeResult.Func Direction => ( GraphCompiler compiler ) => compiler.Input( ResultType.Vector3, compiler.CameraDirection, "The camera's direction" );

	/// <summary>
	/// Camera up direction in world space
	/// </summary>
	[Output( typeof( Vector3 ) )]
	[Hide]
	public static NodeResult.Func DirectionUp => ( GraphCompiler compiler ) => compiler.Input( ResultType.Vector3, compiler.CameraUpDirection, "The camera's up direction" );


	/// <summary>
	/// Camera FOV in radians
	/// </summary>
	[Output( typeof( float ) )]
	[Hide]
	public static NodeResult.Func FOV => ( GraphCompiler compiler ) => compiler.Input( ResultType.Float, compiler.CameraFOV, "The camera's FOV in radians" );

	/// <summary>
	/// Camera's near plane
	/// </summary>
	[Output( typeof( float ) )]
	[Hide]
	public static NodeResult.Func NearPlane => ( GraphCompiler compiler ) => compiler.Input( ResultType.Float, compiler.NearPlane, "The near plane" );

	/// <summary>
	/// Camera's far plane
	/// </summary>
	[Output( typeof( float ) )]
	[Hide]
	public static NodeResult.Func FarPlane => ( GraphCompiler compiler ) => compiler.Input( ResultType.Float, compiler.FarPlane, "The far plane" );
}
