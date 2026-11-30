namespace ShaderGraphPlus;

public static partial class ShaderTemplate
{
	/// <summary>
	/// A post-processing graph as a standalone module (docs/reference/borealis-standalone-modules.md). {0} the description as
	/// comments, {1} the common defines, {2} {3} {4} the vertex stage's globals, functions and body, {5} {6} its and the pixel
	/// stage's includes and render state, {7} {8} the pixel stage's globals and functions, {9} {10} its locals and output.
	/// </summary>
	public static string Module => @"// A post-processing shader ShaderGraph generated from its graph, as a standalone module. Edit the graph, not this file.
{0}
#include ""sbox/pass.slangh""

Mode( Forward );
Mode( Depth );

#include ""sbox/common_features.slangh""

{1}
#include ""sbox/shared.slangh""
#include ""sbox/procedural.slangh""

#define S_UV2 1

struct VertexInput
{{
	#include ""sbox/common_vertex_input.slangh""
	float4 vColor : COLOR0 < Semantic( Color ); >;
}};

struct PixelInput
{{
	#include ""sbox/common_pixel_input.slangh""
	float3 vPositionOs : TEXCOORD14;
	float3 vNormalOs : TEXCOORD15;
	float4 vTangentUOs_flTangentVSign : TANGENT	< Semantic( TangentU_SignV ); >;
	float4 vColor : COLOR0;
	float4 vTintColor : COLOR1;
	#if ( PROGRAM == VFX_PROGRAM_PS )
		bool vFrontFacing : SV_IsFrontFace;
	#endif
}};

#if ( PROGRAM == VFX_PROGRAM_VS )
#include ""sbox/vertex.slangh""
{5}{2}{3}
[shader( ""vertex"" )] PixelInput MainVs( VertexInput v )
{{
{4}
}}
#endif // VS

#if ( PROGRAM == VFX_PROGRAM_PS )
#include ""sbox/pixel.slangh""
{6}{7}{8}
[shader( ""pixel"" )] float4 MainPs( PixelInput i ) : SV_Target0
{{
{9}
{10}
}}
#endif // PS
";

	/// <summary>
	/// The scene's depth for a surface's Depth and Linear Depth nodes, as sbox/classes/depth.slangh reads it: the depth chain's
	/// top mip at a pixel position, normalized by the viewport's depth range, then to view space at the view's centre.
	/// </summary>
	public static string SurfaceDepth => @"
// The scene's depth, from the depth chain the engine binds by attribute
Texture2D g_tDepthChain < Attribute( ""DepthChainDownsample"" ); SrgbRead( false ); >;

float GraphDepth( float2 position )
{
	return g_tDepthChain.Load( int3( position, 0 ) ).r;
}

float GraphLinearDepth( SurfaceInput i, float2 position )
{
	float depth = saturate( ( GraphDepth( position ) - i.DepthRange.x ) / max( i.DepthRange.y - i.DepthRange.x, 1e-6 ) );
	float4 view = mul( i.ProjectionToView, float4( 0, 0, depth, 1 ) );
	return -( view.z / view.w );
}
";

	/// <summary>A lit surface's material before the graph's values: sbox/pixel_material.slangh's defaults, the normal in tangent space.</summary>
	public static string MaterialInit => @"Material m = Material.Init( i );
m.Albedo = float3( 1, 1, 1 );
m.Normal = float3( 0, 0, 1 );
m.Roughness = 1;
m.Metalness = 0;
m.AmbientOcclusion = 1;
m.TintMask = 1;
m.Opacity = 1;
m.Emission = float3( 0, 0, 0 );
m.Transmission = 0;
";

	/// <summary>A lit surface's material after the graph's values: clamped, and its normal from tangent space to world.</summary>
	public static string MaterialOutput => @"
m.AmbientOcclusion = saturate( m.AmbientOcclusion );
m.Roughness = saturate( m.Roughness );
m.Metalness = saturate( m.Metalness );
m.Opacity = saturate( m.Opacity );

// The result node takes the normal in tangent space
m.Normal = TransformNormal( m.Normal, i.Normal, i.TangentU, i.TangentV );
";


	/// <summary>
	/// A function's code as a surface has it: a material texture is a bindless slot (<c>MaterialTexture2D</c>) outside the
	/// preview, which binds its textures by attribute.
	/// </summary>
	public static string ForSurface( string code, bool preview )
	{
		code = code.Replace( "half3", "float3" ).Replace( "half4", "float4" );
		return preview ? code : code.Replace( "in Texture2D ", "in MaterialTexture2D " );
	}
}
