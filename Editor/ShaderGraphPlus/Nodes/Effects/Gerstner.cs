
namespace ShaderGraphPlus.Nodes;

/// <summary>
/// Gerstner Waves
/// </summary>
[Title( "Gerstner Waves" ), Category( "Effects" ), Icon( "waves" )]
public sealed class GerstnerWavesNode : ShaderNodePlus
{
	[JsonIgnore, Hide, Browsable( false )]
	public override Color NodeTitleColor => ShaderGraphPlusTheme.NodeHeaderColors.FunctionNode;

	[Hide]
	public static string GerstnerWaves => @"
float3 GerstnerWaves(float3 vWorldSpacePosition, float2 vDirection, float flWaveLength, float flSpeed, float flAmplitude, float flSteepness, float flNumWaves, float flGravityConstant )
{
		//static const float flGravityConstant = 385.827;
		static const float TwoPI = 6.28318530718;

		float l_3 = TwoPI / flWaveLength;
		float l_7 = (flSteepness / (l_3 * flAmplitude)) * flAmplitude;
		float3 l_10 = abs( vWorldSpacePosition );
		float l_16 = dot( float2( l_10.x, l_10.y ), normalize( vDirection ) * float2( l_3, l_3 ) );
		float l_24 = (l_16 * l_3) - ((sqrt( l_3 * flGravityConstant ) * flSpeed) * g_flTime);
		float l_26 = TwoPI * cos( l_24 );
		float l_32 = TwoPI * sin( l_24 );
		float3 result = float3( l_7 * (vDirection.y * l_26), l_7 * (l_26 * vDirection.x), l_32 * flAmplitude );
		return result;
}
";

	[Title( "World Pos" )]
	[Description( "" )]
	[Input( typeof( Vector3 ) )]
	[Hide]
	public NodeInput WorldPosition { get; set; }

	/// <summary>
	/// Direction of the waves.
	/// </summary>
	[Title( "Direction" )]
	[Input( typeof( Vector2 ) )]
	[Hide]
	public NodeInput Direction { get; set; }

	/// <summary>
	/// How long the waves should be.
	/// </summary>
	[Title( "Wave Length" )]
	[Input( typeof( float ) )]
	[Hide]
	public NodeInput WaveLength { get; set; }

	/// <summary>
	/// How fast the waves should be.
	/// </summary>
	[Title( "Speed" )]
	[Input( typeof( float ) )]
	[Hide]
	public NodeInput Speed { get; set; }

	[Title( "Amplitude" )]
	[Input( typeof( float ) )]
	[Hide]
	public NodeInput Amplitude { get; set; }


	/// <summary>
	/// How steep the waves should be.
	/// </summary>
	[Title( "Steepness" )]
	[Input( typeof( float ) )]
	[Hide]
	public NodeInput Steepness { get; set; }

	/// <summary>
	/// How many waves there should be.
	/// </summary>
	[Title( "Wave Count" )]
	[Input( typeof( float ) )]
	[Hide]
	public NodeInput NumberWaves { get; set; }

	/// <summary>
	/// Gravitational constant to be used. Default is 385.827
	/// </summary>
	[Title( "Gravity Constant" )]
	[Input( typeof( float ) )]
	[Hide]
	public NodeInput GravityConstant { get; set; }

	public GerstnerWavesNode()
	{
		ExpandSize = new Vector2( 32, 0 );
	}

	[InputDefault( nameof ( Direction ) )]
	public Vector2 DefaultDirection { get; set; } = new Vector2( 0.0f, 1.0f );

	[InputDefault( nameof( WaveLength ) )]
	public float DefaultWaveLength { get; set; } = 0.4f;

	[InputDefault( nameof( Speed ) )]
	public float DefaultSpeed { get; set; } = 0.05f;

	[InputDefault( nameof( Amplitude ) )]
	public float DefaultAmplitude { get; set; } = 0.5f;

	[InputDefault( nameof( Steepness ) )]
	public float DefaultSteepness { get; set; } = 0.420f;

	[InputDefault( nameof( NumberWaves ) )]
	public float DefaultNumberWaves { get; set; } = 1.0f;

	/// <summary>
	/// Gravitational constant to be used. Default is 385.827
	/// </summary>
	public float DefaultGravityConstant { get; set; } = 385.827f;

	[Output( typeof( Vector3 ) )]
	[Hide]
	public NodeResult.Func Result => ( GraphCompiler compiler ) =>
	{
		if ( compiler.Graph.Domain is ShaderDomain.PostProcess )
		{
			return NodeResult.Error( $"{DisplayInfo.Name} Is not ment for postprocessing shaders!" );
		}

		var worldPosition = compiler.Result( WorldPosition );
		var direction = compiler.ResultOrDefault( Direction, DefaultDirection );
		var waveLength = compiler.ResultOrDefault( WaveLength, DefaultWaveLength );
		var speed = compiler.ResultOrDefault( Speed, DefaultSpeed );
		var amplitude = compiler.ResultOrDefault( Amplitude, DefaultAmplitude );
		var steepness = compiler.ResultOrDefault( Steepness, DefaultSteepness );
		var numwaves = compiler.ResultOrDefault( NumberWaves, DefaultNumberWaves );
		var gravityConstant = compiler.ResultOrDefault( GravityConstant, DefaultGravityConstant );


		string func = compiler.RegisterHLSLFunction( GerstnerWaves, "GerstnerWaves" );
		string funcCall = compiler.ResultHLSLFunction( func, $"{(worldPosition.IsValid ? worldPosition.Cast( 3 ) : compiler.WorldPosition)}, {direction}, {waveLength}, {speed}, {amplitude}, {steepness}, {numwaves}, {gravityConstant}" );

		return new NodeResult( ResultType.Vector3, funcCall );
	};
}
