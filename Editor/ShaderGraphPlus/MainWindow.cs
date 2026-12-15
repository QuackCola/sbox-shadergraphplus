using Editor;
using System.Text;
using Sandbox.Rendering;
using ShaderGraphPlus.Internal;
using ShaderGraphPlus.Nodes;

using static ShaderGraphPlus.GraphCompiler;

namespace ShaderGraphPlus;

[EditorForAssetType( ShaderGraphPlusGlobals.SubgraphAssetTypeExtension )]
public class MainWindowShaderFunc : MainWindow, IAssetEditor
{
	public override bool IsSubgraph => true;
	public override string FileType => $"{ShaderGraphPlusGlobals.AssetTypeName} Sub-Graph";
	public override string FileExtension => ShaderGraphPlusGlobals.SubgraphAssetTypeExtension;

	void IAssetEditor.SelectMember( string memberName )
	{
		throw new NotImplementedException();
	}
}

[EditorForAssetType( ShaderGraphPlusGlobals.AssetTypeExtension )]
[EditorApp( ShaderGraphPlusGlobals.AssetTypeName, "gradient", "edit shaders" )]
public class MainWindowShader : MainWindow, IAssetEditor
{
	public override bool IsSubgraph => false;
	public override string FileType => ShaderGraphPlusGlobals.AssetTypeName;
	public override string FileExtension => ShaderGraphPlusGlobals.AssetTypeExtension;

	void IAssetEditor.SelectMember( string memberName )
	{
		throw new NotImplementedException();
	}
}

public class MainWindow : DockWindow
{
	public virtual bool IsSubgraph => false;
	public virtual string FileType => ShaderGraphPlusGlobals.AssetTypeName;
	public virtual string FileExtension => ShaderGraphPlusGlobals.AssetTypeExtension;

	private ShaderGraphPlus _graph;
	private ShaderGraphPlusView _graphView;
	private BlackboardView _blackboardView;
	private Asset _asset;

	private ShaderTemplateResource _shaderTemplate;

	private DockWidget _centralDock;
	private Widget _graphCanvas;
	private Widget _blackboardCanvas;
	private Properties _properties;
	private PreviewPanel _preview;
	private Output _output;
	private UndoHistory _undoHistory;
	private PaletteWidget _palette;
	private TextEditAreaWidget _generatedCodeTextView;

	private readonly UndoStack _undoStack = new();
	public UndoStack UndoStack => _undoStack;

	private Option _undoOption;
	private Option _redoOption;

	private Option _undoMenuOption;
	private Option _redoMenuOption;

	private Option _autoCompileOption;

	private bool _dirty = false;
	private bool _autoCompile = true;

	private string _generatedCode;

	private readonly Dictionary<string, bool> _boolAttributes = new();
	private readonly Dictionary<string, int> _intAttributes = new();
	private readonly Dictionary<string, float> _floatAttributes = new();
	private readonly Dictionary<string, Vector2> _float2Attributes = new();
	private readonly Dictionary<string, Vector3> _float3Attributes = new();
	private readonly Dictionary<string, Color> _float4Attributes = new();
	private readonly Dictionary<string, SamplerState> _samplerStateAttributes = new();
	private readonly Dictionary<string, Texture> _textureAttributes = new();
	private readonly Dictionary<string, int> _dynamicComboIntAttributes = new();
	private readonly Dictionary<string, int> _shaderFeatures = new();

	private bool _isCompiling = false;
	private bool _isPendingCompile = false;
	private RealTimeSince _timeSinceCompile;

	private Menu _recentFilesMenu;
	private readonly List<string> _recentFiles = new();
	private Option _fileHistoryBack;
	private Option _fileHistoryForward;
	private Option _fileHistoryHome;

	private List<string> _fileHistory = new();
	private int _fileHistoryPosition = 0;

	private string _previewPath;

	public bool CanOpenMultipleAssets => true;
	public bool EnableNodePreview => _preview.Preview.EnableNodePreview;

	private Dictionary<string, ShaderFeatureBase> _registeredShaderFeatures = new();

	public string AssetPath => _asset?.Path;
	public ShaderGraphPlus Graph => _graph;

	private readonly List<string> EditorErrors = new();
	private readonly List<string> EditorWarnings = new();

	/// <summary>
	/// Error list.
	/// </summary>
	public IEnumerable<GraphIssue> Errors => EditorErrors
		.Select( x => new GraphIssue { Node = null, Message = x, IsWarning = false } );

	/// <summary>
	/// Warning list.
	/// </summary>
	public IEnumerable<GraphIssue> Warnings => EditorWarnings
		.Select( x => new GraphIssue { Node = null, Message = x, IsWarning = true } );

	public SelectionSystem Selection { get; set; }

	public MainWindow()
	{
		DeleteOnClose = true;

		Title = FileType;
		Size = new Vector2( 1700, 1050 );

		Selection = new SelectionSystem();

		_graph = new ShaderGraphPlus()
		{
			Title = "untitled",
			IsSubgraph = IsSubgraph
		};

		CreateToolBar();

		_recentFiles = Editor.FileSystem.Temporary.ReadJsonOrDefault( "shadergraphplus_recentfiles.json", _recentFiles )
			.Where( x => System.IO.File.Exists( x ) ).ToList();

		CreateUI();
		Show();
		StateCookie = ShaderGraphPlusGlobals.ShaderGraphEditorStateCookieName;
		CreateNew();

		EditorEvent.Run( ShaderGraphPlusGlobals.EditorEvents.ShaderGraphPlusEditorCreated );
	}

	public void AssetOpen( Asset asset )
	{
		if ( asset == null || string.IsNullOrWhiteSpace( asset.AbsolutePath ) )
			return;

		Open( asset.AbsolutePath );
	}

	private void RestoreShader()
	{
		if ( !_preview.IsValid() )
			return;

		_preview.Material = Material.Load( "materials/core/shader_editor.vmat" );
	}

	public void OnDeselected( object oldSelection )
	{

	}

	internal bool IsParameterSelected( object target ) => Selection.OfType<BlackboardParameter>().FirstOrDefault() == target;

	public void OnParameterSelected( IBlackboardParameter parameter )
	{
		Selection.Set( parameter );
		_blackboardCanvas.Update();
	}

	public void OnSelected( object selection )
	{
		void SetDefaultSelection()
		{
			Selection.Set( _graph );
		}

		if ( selection != null )
		{
			if ( selection is BaseNodePlus node )
			{

				if ( node is IBlackboardNode blackboardNode )
				{
					// For now only select a blackboard parameter when _graphView only has 1 selection.
					if ( _graphView.SelectedItems.Count() == 1 )
					{
						if ( blackboardNode.ParameterIdentifier != default )
						{
							if ( _graph.TryFindParameter( blackboardNode.ParameterIdentifier, out var parameter ) )
							{
								OnParameterSelected( parameter );
							}
							else
							{
								SetDefaultSelection();
							}

						}
					}
					else
					{
						SetDefaultSelection();
					}
				}
				else
				{
					Selection.Set( node );
				}

				if ( EnableNodePreview && (node != null && node.CanPreview) )
				{
					_preview.SetStage( node.PreviewID );
				}
				else
				{
					_preview.SetStage( ShaderGraphPlusGlobals.GraphCompiler.NoNodePreviewID );
				}

				return;
			}

			Selection.Set( selection );
		}
		else
		{
			SetDefaultSelection();
			return;
		}
	}

	internal void OnGraphViewClicked()
	{
		// Fixes not being able to select the graph in the GraphView when the latest target was a BlackboardParameter.
		if ( _properties.Target is BlackboardParameter || _properties.Target is GroupData )
		{
			OnSelected( null );
			_blackboardCanvas.Update();
		}
	}

	private void OpenGeneratedShader()
	{
		if ( _asset is null )
		{
			Save();
		}
		else
		{
			var path = System.IO.Path.ChangeExtension( _asset.AbsolutePath, ".shader" );
			var asset = AssetSystem.FindByPath( path );

			asset?.OpenInEditor();
		}
	}

	private void OpenTempGeneratedShader()
	{
		if ( !_dirty )
		{
			SetDirty();
		}

		var assetPath = $"shadergraphplus/{_asset?.Name ?? "untitled"}_shadergraphplus.generated.shader";
		var resourcePath = System.IO.Path.Combine( Editor.FileSystem.Temporary.GetFullPath( "/temp" ), assetPath );
		var asset = AssetSystem.FindByPath( resourcePath );

		asset?.OpenInEditor();
	}

	private void OpenShaderGraphProjectTxt()
	{
		if ( _asset is null )
		{
			Save();
		}
		else
		{
			var path = _asset.AbsolutePath;
			Utilities.Path.OpenInNotepad( path );
		}
	}

	private void Screenshot()
	{
		if ( _asset is null )
			return;

		var path = Editor.FileSystem.Root.GetFullPath( $"/screenshots/shadergraphplus/{_asset.Name}.png" );
		System.IO.Directory.CreateDirectory( System.IO.Path.GetDirectoryName( path ) );

		_graphView.Capture( $"screenshots/shadergraphplus/{_asset.Name}.png" );

		EditorUtility.OpenFolder( path );
	}

	/// <summary>
	/// The preview's surface or module name: the graph's, and a hash of the code.
	/// </summary>
	private string PreviewName( string code )
	{
		var hash = System.Security.Cryptography.SHA256.HashData( System.Text.Encoding.UTF8.GetBytes( code ) );
		return $"sgp_{SurfaceName( _asset?.Name ?? "untitled" )}_{Convert.ToHexString( hash, 0, 4 ).ToLowerInvariant()}";
	}

	/// <summary>
	/// A graph's surface name (<see cref="GraphCompiler.SurfaceName"/>).
	/// </summary>
	internal static string SurfaceName( string name ) => GraphCompiler.SurfaceName( name );

	protected virtual void Compile()
	{
		_shaderCompileErrors.Clear();

		if ( string.IsNullOrWhiteSpace( _generatedCode ) )
		{
			RestoreShader();

			return;
		}

		if ( _isCompiling )
		{
			_isPendingCompile = true;

			return;
		}

		// The preview's Slang shader, named for what it holds: a change is a new shader, so nothing compiled earlier is drawn
		// for it, and the previous one goes
		var previewName = PreviewName( _generatedCode );
		var resourcePath = $".source2/temp/shadergraphplus/{previewName}.shader";

		/*
		Editor.FileSystem.Root.CreateDirectory( ".source2/temp/shadergraphplus" );
		Editor.FileSystem.Root.WriteAllText( resourcePath, _generatedCode );
		if ( _previewPath is not null && _previewPath != resourcePath && Editor.FileSystem.Root.FileExists( _previewPath ) )
		{
			Editor.FileSystem.Root.DeleteFile( _previewPath );
			Editor.FileSystem.Root.DeleteFile( $"{_previewPath}.meta" );
		}
		*/
		_previewPath = resourcePath;

		_isCompiling = true;
		_preview.IsCompiling = _isCompiling;

		RestoreShader();

		_timeSinceCompile = 0;

		//CompileAsync( resourcePath, _graph.Domain == ShaderDomain.PostProcess );
		CompileAsync( null, _graph.Domain == ShaderDomain.PostProcess );
	}

	private async void CompileAsync( string path, bool module )
	{
		if ( !string.IsNullOrWhiteSpace( path ) )
		{
			var full = Editor.FileSystem.Root.GetFullPath( path );

			// A surface compiles with every pass, a post-processing module with its stages: the shader compiler's own errors
			string errors;
			try
			{
				errors = module ? await Task.Run( () => ShaderUpgrade.CompileModule( full ) ) : await ShaderUpgrade.CompileSurfaceAsync( full );
			}
			catch ( Exception e )
			{
				errors = e.Message;
			}

			MainThread.Queue( () =>
			{
				if ( errors is not null )
					_shaderCompileErrors.AddRange( errors.Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ) );

				OnCompileFinished( errors is null ? 0 : 1 );
			} );
		}
		else
		{
			List<string> errors = null;
			Shader shader = null;

			try
			{
				shader = await Shader.CompileAsync( $"{System.IO.Path.GetFileNameWithoutExtension( _previewPath )}_generated", _generatedCode );
			}
			catch ( ShaderCompileException e )
			{
				errors = e.Errors.ToList();
			}

			MainThread.Queue( () =>
			{
				if ( errors is not null )
				{
					_shaderCompileErrors.AddRange( errors );
				}

				OnCompileFinished( errors is null ? 0 : 1, shader );
			} );
		}
	}

	private readonly List<string> _shaderCompileErrors = new();

	private struct StatusMessage
	{
		public string Status { get; set; }
		public string Message { get; set; }
	}

	internal void OnOutputData( object sender, DataReceivedEventArgs e )
	{
		var str = e.Data;
		if ( str == null )
			return;

		MainThread.Queue( () =>
		{
			var trimmed = str.Trim();
			if ( trimmed.StartsWith( '{' ) && trimmed.EndsWith( '}' ) )
			{
				var status = Json.Deserialize<StatusMessage>( trimmed );
				if ( status.Status == "Error" )
				{
					if ( !string.IsNullOrWhiteSpace( status.Message ) )
					{
						var lines = status.Message.Split( '\n' );
						foreach ( var line in lines.Where( x => !string.IsNullOrWhiteSpace( x ) ) )
						{
							_shaderCompileErrors.Add( line );
						}
					}
				}
			}
		} );
	}

	internal void OnErrorData( object sender, DataReceivedEventArgs e )
	{
		if ( e == null || e.Data == null )
			return;

		MainThread.Queue( () =>
		{
			var error = $"{e.Data}";
			if ( !string.IsNullOrWhiteSpace( error ) )
				_shaderCompileErrors.Add( error );
		} );
	}

	private void OnCompileFinished( int exitCode, Shader compiledShader = null )
	{
		_isCompiling = false;

		if ( _isPendingCompile )
		{
			_isPendingCompile = false;

			Compile();

			return;
		}

		if ( exitCode == 0 && _shaderCompileErrors.Count == 0 )
		{
			SGPLogger.Info( $"Compile finished in {_timeSinceCompile}" );

			if ( compiledShader == null )
			{
				// The .shader under the temporary folder the game reads: Slang by its content, so the material system draws it as a module
				var shaderPath = $"shadergraphplus/{System.IO.Path.GetFileNameWithoutExtension( _previewPath )}.shader";

				_preview.Material = Material.Create( $"{System.IO.Path.GetFileNameWithoutExtension( _previewPath )}_generated", shaderPath );
			}
			else
			{
				var material = Material.FromShader( compiledShader );
				_preview.Material = material;
				Log.Info( material.Name );
			}
		}
		else
		{
			SGPLogger.Error( $"Compile failed in {_timeSinceCompile}" );

			_output.GraphIssues = _shaderCompileErrors.Select( x => new GraphCompiler.GraphIssue { Message = x, IsWarning = false } ).ToList();
			DockManager.RaiseDock( "Output" );

			RestoreShader();
			ClearAttributes();
		}

		_preview.IsCompiling = _isCompiling;
		_preview.PostProcessing = _graph.Domain == ShaderDomain.PostProcess;

		_shaderCompileErrors.Clear();
	}

	private void OnAttribute( string name, object value )
	{
		if ( value == null )
			return;

		switch ( value )
		{
			case Color v:
				if ( _float4Attributes.TryAdd( name, v ) )
				{
					_preview?.SetAttribute( name, v );
				}
				break;
			case Vector4 v:
				if ( _float4Attributes.TryAdd( name, v ) )
				{
					_preview?.SetAttribute( name, (Color)v );
				}
				break;
			case Vector3 v:
				if ( _float3Attributes.TryAdd( name, v ) )
				{
					_preview?.SetAttribute( name, v );
				}
				break;
			case Vector2 v:
				if ( _float2Attributes.TryAdd( name, v ) )
				{
					_preview?.SetAttribute( name, v );
				}
				break;
			case float v:
				if ( _floatAttributes.TryAdd( name, v ) )
				{
					_preview?.SetAttribute( name, v );
				}
				break;
			case int v:
				if ( _intAttributes.TryAdd( name, v ) )
				{
					_preview?.SetAttribute( name, v );
				}
				break;
			case bool v:
				if ( _boolAttributes.TryAdd( name, v ) )
				{
					_preview?.SetAttribute( name, v );
				}
				break;
			case Texture v:
				if ( _textureAttributes.TryAdd( name, v ) )
				{
					_preview?.SetAttribute( name, v );
				}
				break;
			case Sampler v:
				if ( _samplerStateAttributes.TryAdd( name, (SamplerState)v ) )
				{
					_preview?.SetAttribute( name, (SamplerState)v );
				}
				break;
			case ShaderFeatureWrapper v:
				if ( _shaderFeatures.TryAdd( v.FeatureName, v.Value ) )
				{
					_preview?.SetFeature( v.FeatureName, v.Value );
				}
				break;
			case DynamicComboWrapper v:
				if ( _dynamicComboIntAttributes.TryAdd( v.ComboName, v.Value ) )
				{
					_preview?.SetDynamicCombo( v.ComboName, v.Value );
				}
				break;
			default:
				throw new InvalidOperationException( $"Unsupported attribute type: \"{value.GetType()}\"" );
		}
	}

	private void RegisterShaderFeatures( out List<string> registrationIssues )
	{
		_registeredShaderFeatures.Clear();
		registrationIssues = new();

		var features = _graph.Parameters.OfType<IBlackboardShaderFeatureParameter>();

		foreach ( var feature in features )
		{
			ShaderFeatureBase shaderFeature = default;

			if ( feature is ShaderFeatureBooleanParameter boolFeatureParam )
			{
				shaderFeature = new ShaderFeatureBoolean()
				{
					Name = boolFeatureParam.Name,
					HeaderName = boolFeatureParam.HeaderName,
					Description = boolFeatureParam.Description,
				};
			}
			else if ( feature is ShaderFeatureEnumParameter enumFeatureParam )
			{
				shaderFeature = new ShaderFeatureEnum()
				{
					Name = enumFeatureParam.Name,
					HeaderName = enumFeatureParam.HeaderName,
					Description = enumFeatureParam.Description,
					Options = enumFeatureParam.Options,
				};
			}

			if ( shaderFeature.IsValid && !_registeredShaderFeatures.ContainsKey( shaderFeature.Name ) )
			{
				_registeredShaderFeatures.Add( shaderFeature.Name, shaderFeature );
			}
		}
	}

	private void OnError( IEnumerable<GraphCompiler.GraphIssue> issues )
	{
		_output.GraphIssues = issues.ToList();
		DockManager.RaiseDock( "Output" );

		_generatedCode = null;
		_generatedCodeTextView.Value = "";

		RestoreShader();
	}

	private void OnWarning( IEnumerable<GraphCompiler.GraphIssue> issues )
	{
		_output.GraphIssues = issues.ToList();
		DockManager.RaiseDock( "Output" );
	}

	private string GeneratePreviewCode()
	{
		EditorWarnings.Clear();
		EditorErrors.Clear();

		// SkyBox2D.SkyMaterial requires that the shader name contains the substring 'sky' in the name.
		if ( _graph.Domain == ShaderDomain.Sky && (_asset == null || !_asset.Name.Contains( "sky" )) )
		{
			EditorErrors.Add( "The graph name must contain the string 'sky'" );
		}

		if ( _graph.HasTemplate )
		{
			if ( !_graph.ShaderTypeInfo.IsValid )
			{
				// Template shat the bed when trying to load.
				EditorErrors.Add( $"Shader Template \"{_graph.ShaderType}\" failed to load. Template may be incompatable with the current version and will need to be upgraded." );
			}
			else if ( !_shaderTemplate.Validate( _graph.ShaderType, out var tagErrors ) )
			{
				// Template loaded but there are issues with the template code.
				EditorErrors.AddRange( tagErrors );
			}
		}

		foreach ( var parameter in _graph.Parameters )
		{
			if ( !parameter.CheckParameter( out var parameterErrors ) )
			{
				EditorErrors.AddRange( parameterErrors );
			}
		}

		// Go ahead preregister anything before iterating over all the nodes in the graph.
		RegisterShaderFeatures( out List<string> featureErrors );

		if ( featureErrors.Any() )
		{
			EditorErrors.AddRange( featureErrors );
		}

		// Dont bother trying to generate the preview code if there are any errors.
		if ( EditorErrors.Any() )
		{
			OnError( Errors );
			return null;
		}

		if ( _autoCompile )
		{
			ClearAttributes();
		}

		var resultNode = _graph.Nodes.OfType<BaseResult>().FirstOrDefault();
		var compiler = new GraphCompiler( _graph, _shaderTemplate, _registeredShaderFeatures, true )
		{
			Name = $"sgp_{SurfaceName( _asset?.Name ?? "untitled" )}"
		};
		compiler.OnAttribute = OnAttribute;

		var nodeErrors = new List<GraphCompiler.GraphIssue>();
		var nodeWarnings = new List<GraphCompiler.GraphIssue>();
		var evaluatedCustomFunctions = new List<string>();

		if ( _autoCompile )
		{
			compiler.OnAttribute = OnAttribute;
		}

		// Evaluate all nodes
		foreach ( var node in _graph.Nodes.OfType<BaseNodePlus>() )
		{
			node.ClearError();

			// Assign a PreviewID to any Previewable node.
			if ( node.CanPreview )
			{
				node.PreviewID = compiler.PreviewID++;
			}

			if ( node is IWarningNode warningNode )
			{
				node.HasWarning = false;

				var warnings = warningNode.GetWarnings();
				if ( warnings.Count > 0 )
				{
					node.HasWarning = true;
					foreach ( var warning in warnings )
					{
						nodeWarnings.Add( new() { Message = warning, Node = node, IsWarning = true } );
					}
				}
			}

			if ( node is IErroringNode erroringNode )
			{
				node.ClearError();

				var errors = erroringNode.GetErrors();
				if ( errors.Count > 0 )
				{
					node.HasError = true;

					var errorSb = new StringBuilder();
					foreach ( var error in errors )
					{
						nodeErrors.Add( new() { Message = error, Node = node, IsWarning = false } );

						errorSb.AppendLine( error );
					}

					node.ErrorMessage = errorSb.ToString();
				}
			}

			if ( node is PreviewableNode previewableNode )
			{
				previewableNode.EvaluatePreview( compiler );
			}

			if ( node is CustomFunctionNode customFunctionNode )
			{
				if ( !string.IsNullOrWhiteSpace( customFunctionNode.Name ) )
				{
					node.ClearError();

					if ( evaluatedCustomFunctions.Contains( customFunctionNode.Name ) )
					{
						node.HasError = true;
						node.ErrorMessage = "Duplicate Custom Function node";
						nodeErrors.Add( new() { Message = node.ErrorMessage, Node = node, IsWarning = false } );
					}
					else
					{
						evaluatedCustomFunctions.Add( customFunctionNode.Name );
					}
				}
			}

			var property = node.GetType().GetProperties( BindingFlags.Instance | BindingFlags.Public | BindingFlags.Static )
				.FirstOrDefault( x => x.GetGetMethod() != null && x.PropertyType == typeof( NodeResult.Func ) );

			if ( property == null )
				continue;

			var output = property.GetCustomAttribute<BaseNodePlus.OutputAttribute>();
			if ( output == null )
				continue;

			var result = compiler.Result( new NodeInput { Identifier = node.Identifier, Output = property.Name } );
			if ( !result.IsValid() )
				continue;

			Type componentType = null;
			if ( result.ResultType == ResultType.VoidFunction )
			{
				componentType = result.Components switch
				{
					int r when r == 1 => typeof( float ),
					int r when r == 2 => typeof( Vector2 ),
					int r when r == 3 => typeof( Vector3 ),
					int r when r == 4 => typeof( Vector4 ),
					_ => throw new NotImplementedException(),
				};
			}
			else
			{
				componentType = result.ResultType switch
				{
					ResultType.Bool => typeof( bool ),
					ResultType.Int => typeof( int ),
					ResultType.Float => typeof( float ),
					ResultType.Vector2 => typeof( Vector2 ),
					ResultType.Vector3 => typeof( Vector3 ),
					ResultType.Vector4 => typeof( Vector4 ),
					ResultType.Float2x2 => typeof( Float2x2 ),
					ResultType.Float3x3 => typeof( Float3x3 ),
					ResultType.Float4x4 => typeof( Float4x4 ),
					ResultType.Sampler => typeof( Sampler ),
					ResultType.Texture2D => typeof( Texture ),
					ResultType.TextureCube => typeof( Texture ),
					ResultType.Gradient => typeof( Gradient ),
					_ => throw new Exception( $"Unsupported ResultType \"{result.ResultType}\"" ),
				};
			}

			if ( componentType == null )
				continue;

			// While we're here, let's check the output plugs and update their handle configs to the result type
			var nodeUI = _graphView.FindNode( node );
			if ( !nodeUI.IsValid() )
				continue;

			var plugOut = nodeUI.Outputs.FirstOrDefault( x => ((BasePlug)x.Inner).Info.Property == property );
			if ( !plugOut.IsValid() )
				continue;

			plugOut.PropertyType = componentType;

			// We also have to update everything so they get repainted

			nodeUI.Update();

			foreach ( var input in nodeUI.Inputs )
			{
				if ( !input.IsValid() || !input.Connection.IsValid() )
					continue;

				input.Connection.Update();
			}
		}

		if ( _properties.IsValid() && _properties.Target is BaseNodePlus targetNode && targetNode.CanPreview )
		{
			_preview.SetStage( targetNode.PreviewID );
		}
		else
		{
			_preview.SetStage( ShaderGraphPlusGlobals.GraphCompiler.NoNodePreviewID );
		}

		if ( resultNode != null && !IsSubgraph )
		{
			UpdateNodeUI( resultNode );
		}
		else if ( IsSubgraph )
		{
			foreach ( var subgraphOutput in _graph.Nodes.OfType<SubgraphOutput>() )
			{
				UpdateNodeUI( subgraphOutput );
			}
		}

		var code = compiler.Generate();

		nodeWarnings.AddRange( compiler.Warnings );
		nodeErrors.AddRange( compiler.Errors );

		if ( nodeWarnings.Any() )
		{
			if ( nodeErrors.Any() )
			{
				nodeWarnings.AddRange( nodeErrors );
				OnError( nodeWarnings );

				return null;
			}
			else
			{
				OnWarning( nodeWarnings );
			}
		}
		else
		{
			_output.ClearWarnings();
		}

		if ( nodeErrors.Any() )
		{
			OnError( nodeErrors );

			return null;
		}
		else
		{
			_output.ClearErrors();
		}

		if ( _generatedCode != code )
		{
			_generatedCode = code;

			if ( _autoCompile )
			{
				Compile();
			}
		}

		return code;
	}

	private void UpdateNodeUI( BaseNodePlus node )
	{
		var nodeUI = _graphView.FindNode( node );

		if ( nodeUI.IsValid() )
		{
			nodeUI.Update();

			foreach ( var input in nodeUI.Inputs )
			{
				if ( !input.IsValid() || !input.Connection.IsValid() )
					continue;

				input.Connection.Update();
			}
		}
	}

	/// <summary>
	/// Whether the graph's Slang can be written to <paramref name="shaderPath"/>, the <c>.shader</c> beside it: when there's
	/// none, it's Slang (the graph's own from an earlier save), or it's a VFX shader an earlier save of the graph generated
	/// (its template's lines), which goes with its compiled file. A VFX shader written by hand is never written over.
	/// </summary>
	private static bool ClaimShaderPath( string shaderPath )
	{
		if ( !System.IO.File.Exists( shaderPath ) )
			return true;

		var text = System.IO.File.ReadAllText( shaderPath );
		if ( !ShaderUpgrade.IsLegacySource( text ) )
			return true;

		var generated = text.Contains( "#include \"procedural.hlsl\"" ) && text.Contains( "#define S_UV2 1" )
			&& text.Contains( "PixelInput MainVs( VertexInput v )" ) && text.Contains( "float4 MainPs( PixelInput i ) : SV_Target0" );
		if ( !generated )
		{
			SGPLogger.Warning( $"{System.IO.Path.GetFileName( shaderPath )} is beside the graph and is a VFX shader it didn't generate: the graph's Slang isn't written over it. Move it away and save again" );
			return false;
		}

		AssetSystem.FindByPath( shaderPath )?.Delete();
		if ( System.IO.File.Exists( shaderPath ) ) System.IO.File.Delete( shaderPath );
		if ( System.IO.File.Exists( shaderPath + "_c" ) ) System.IO.File.Delete( shaderPath + "_c" );
		SGPLogger.Info( $"The graph is Slang now; replaced the VFX shader it generated before ({System.IO.Path.GetFileName( shaderPath )})" );
		return true;
	}

	/// <summary>
	/// Remove the <c>.slang</c> an earlier save of the graph wrote beside it, before Slang shaders were <c>.shader</c> files,
	/// with its compile: only one the graph generated (its procedural include), never a module written by hand.
	/// </summary>
	private static void RemoveGeneratedSlang( string slangPath )
	{
		if ( !System.IO.File.Exists( slangPath ) || !System.IO.File.ReadAllText( slangPath ).Contains( "#include \"sbox/procedural.slangh\"" ) )
			return;

		AssetSystem.FindByPath( slangPath )?.Delete();

		if ( System.IO.File.Exists( slangPath ) )
			System.IO.File.Delete( slangPath );

		if ( System.IO.File.Exists( slangPath + "_c" ) )
			System.IO.File.Delete( slangPath + "_c" );

		SGPLogger.Info( $"the graph's shader is {System.IO.Path.GetFileNameWithoutExtension( slangPath )}.shader now; removed the .slang an earlier save wrote" );
	}

	private string GenerateShaderCode()
	{
		// Go ahead preregister anything before iterating over all the nodes in the graph.
		RegisterShaderFeatures( out _ );

		var compiler = new GraphCompiler( _graph, _shaderTemplate, _registeredShaderFeatures, false );
		{
			Name = SurfaceName( _asset?.Name ?? "untitled" );
		}
		;

		return compiler.Generate();
	}

	public void OnUndoPushed()
	{
		_undoHistory.History = _undoStack.Names;
	}

	public void SetDirty( bool evaluate = true )
	{
		Update();

		_dirty = true;
		_blackboardView.OnGraphDirty();

		UpdateTitle();

		if ( evaluate )
			GeneratePreviewCode();
	}

	[EditorEvent.Frame]
	protected void Frame()
	{
		_undoOption.Enabled = _undoStack.CanUndo;
		_redoOption.Enabled = _undoStack.CanRedo;
		_undoMenuOption.Enabled = _undoStack.CanUndo;
		_redoMenuOption.Enabled = _undoStack.CanRedo;

		_undoOption.Text = _undoStack.UndoName;
		_redoOption.Text = _undoStack.RedoName;
		_undoMenuOption.Text = _undoStack.UndoName ?? "Undo";
		_redoMenuOption.Text = _undoStack.RedoName ?? "Redo";

		_undoOption.StatusTip = _undoStack.UndoName;
		_redoOption.StatusTip = _undoStack.RedoName;
		_undoMenuOption.StatusTip = _undoStack.UndoName;
		_redoMenuOption.StatusTip = _undoStack.RedoName;

		if ( _undoHistory is not null )
		{
			_undoHistory.UndoLevel = _undoStack.UndoLevel;
		}

		CheckForChanges();
	}

	private void CheckForChanges()
	{
		bool wasDirty = false;
		foreach ( var node in _graph.Nodes )
		{
			if ( node is ShaderNodePlus shaderNode && shaderNode.IsDirty )
			{
				shaderNode.IsDirty = false;
				wasDirty = true;
			}
		}
		if ( wasDirty )
		{
			_graphView.ChildValuesChanged( null );
		}
	}

	[Shortcut( "editor.undo", "CTRL+Z", ShortcutType.Window )]
	private void Undo()
	{
		if ( _undoStack.Undo() is UndoOp op )
		{
			SGPLogger.Info( $"Undo ({op.name})" );

			_redoOption.Enabled = _undoStack.CanUndo;

			_graph.ClearNodes();
			_graph.ClearGroupData();
			_graph.ClearParameters();

			_graph.DeserializeNodes( op.undoBuffer, true );
			_graph.DeserializeGroupData( op.undoBuffer );
			_graph.DeserializeParameters( op.undoBuffer );

			_graphView.RebuildFromGraph();
			_blackboardView.RebuildFromGraph();

			SetDirty();
		}
	}

	[Shortcut( "editor.redo", "CTRL+Y", ShortcutType.Window )]
	private void Redo()
	{
		if ( _undoStack.Redo() is UndoOp op )
		{
			SGPLogger.Info( $"Redo ({op.name})" );

			_redoOption.Enabled = _undoStack.CanRedo;

			_graph.ClearNodes();
			_graph.ClearGroupData();
			_graph.ClearParameters();

			_graph.DeserializeNodes( op.redoBuffer, true );
			_graph.DeserializeGroupData( op.redoBuffer );
			_graph.DeserializeParameters( op.redoBuffer );

			_graphView.RebuildFromGraph();
			_blackboardView.RebuildFromGraph();

			SetDirty();
		}
	}

	private void SetUndoLevel( int level )
	{
		if ( _undoStack.SetUndoLevel( level ) is UndoOp op )
		{
			SGPLogger.Info( $"SetUndoLevel ({op.name})" );

			_graph.ClearNodes();
			_graph.ClearGroupData();
			_graph.ClearParameters();

			_graph.DeserializeNodes( op.redoBuffer, true );
			_graph.DeserializeGroupData( op.redoBuffer );
			_graph.DeserializeParameters( op.redoBuffer );

			_graphView.RebuildFromGraph();
			_blackboardView.RebuildFromGraph();

			SetDirty();
		}
	}

	[Shortcut( "editor.cut", "CTRL+X", ShortcutType.Window )]
	private void CutSelection()
	{
		_graphView.CutSelection();
	}

	[Shortcut( "editor.copy", "CTRL+C", ShortcutType.Window )]
	private void CopySelection()
	{
		_graphView.CopySelection();
	}

	[Shortcut( "editor.paste", "CTRL+V", ShortcutType.Window )]
	private void PasteSelection()
	{
		_graphView.PasteSelection();
	}

	[Shortcut( "editor.duplicate", "CTRL+D", ShortcutType.Window )]
	private void DuplicateSelection()
	{
		_graphView.DuplicateSelection();
	}

	[Shortcut( "editor.select-all", "CTRL+A", ShortcutType.Window )]
	private void SelectAll()
	{
		_graphView.SelectAll();
	}

	[Shortcut( "editor.clear-selection", "ESC", ShortcutType.Window )]
	private void ClearSelection()
	{
		_graphView.ClearSelection();
	}

	[Shortcut( "gameObject.frame", "F", ShortcutType.Window )]
	private void CenterOnSelection()
	{
		_graphView.CenterOnSelection();
	}

	private void CreateToolBar()
	{
		var toolBar = new ToolBar( this, "ShaderGraphPlusToolbar" );
		AddToolBar( toolBar, ToolbarPosition.Top );

		toolBar.AddOption( "New", "common/new.png", New ).StatusTip = "New Graph";
		toolBar.AddOption( "Open", "common/open.png", Open ).StatusTip = "Open Graph";
		toolBar.AddOption( "Save", "common/save.png", () => Save() ).StatusTip = "Save Graph";

		toolBar.AddSeparator();

		_undoOption = toolBar.AddOption( "Undo", "undo", Undo );
		_redoOption = toolBar.AddOption( "Redo", "redo", Redo );

		toolBar.AddSeparator();

		toolBar.AddOption( "Cut", "common/cut.png", CutSelection );
		toolBar.AddOption( "Copy", "common/copy.png", CopySelection );
		toolBar.AddOption( "Paste", "common/paste.png", PasteSelection );
		toolBar.AddOption( "Select All", "select_all", SelectAll );

		toolBar.AddSeparator();

		toolBar.AddOption( "Compile", "refresh", () => Compile() ).StatusTip = "Compile Graph";
		_autoCompileOption = toolBar.AddOption( "Toggle Auto Compile", "model_editor/auto_recompile.png", () =>
		{
			_autoCompile = !_autoCompile;

			if ( _autoCompile )
			{
				Compile();
				//SetDirty();
			}

			_autoCompileOption.Icon = $"{(_autoCompile ? "model_editor/auto_recompile.png" : "model_editor/supress_auto_recompile.png")}";
		} );
		_autoCompileOption.StatusTip = "Enable or Disable graph auto compile.";

		toolBar.AddOption( "Open Generated Shader", "common/edit.png", () => OpenGeneratedShader() ).StatusTip = "Open Generated Shader";
		toolBar.AddOption( "Take Screenshot", "photo_camera", Screenshot ).StatusTip = "Take Screenshot";

		_undoOption.Enabled = false;
		_redoOption.Enabled = false;
	}

	public void BuildMenuBar()
	{
		var file = MenuBar.AddMenu( "File" );
		file.AddOption( "New", "common/new.png", New, "editor.new" ).StatusTip = "New Graph";
		file.AddOption( "Open", "common/open.png", Open, "editor.open" ).StatusTip = "Open Graph";
		file.AddOption( "Save", "common/save.png", Save, "editor.save" ).StatusTip = "Save Graph";
		file.AddOption( "Save As...", "common/save.png", SaveAs, "editor.save-as" ).StatusTip = "Save Graph As...";

		file.AddSeparator();

		file.AddOption( "Reload Shader Template", "common/reload.png", () =>
		{
			LoadShaderTypeInfo();
			SetDirty();
		} );

		file.AddSeparator();

		_recentFilesMenu = file.AddMenu( "Recent Files" );

		file.AddSeparator();

		file.AddOption( "Quit", null, Quit, "editor.quit" ).StatusTip = "Quit";

		var edit = MenuBar.AddMenu( "Edit" );
		_undoMenuOption = edit.AddOption( "Undo", "undo", Undo, "editor.undo" );
		_redoMenuOption = edit.AddOption( "Redo", "redo", Redo, "editor.redo" );
		_undoMenuOption.Enabled = _undoStack.CanUndo;
		_redoMenuOption.Enabled = _undoStack.CanRedo;

		edit.AddSeparator();
		edit.AddOption( "Cut", "common/cut.png", CutSelection, "editor.cut" );
		edit.AddOption( "Copy", "common/copy.png", CopySelection, "editor.copy" );
		edit.AddOption( "Paste", "common/paste.png", PasteSelection, "editor.paste" );
		edit.AddOption( "Select All", "select_all", SelectAll, "editor.select-all" );

		var debug = MenuBar.AddMenu( "Debug" );
		debug.AddSeparator();
		debug.AddOption( "Open Temp Shader", "common/edit.png", OpenTempGeneratedShader );
		debug.AddOption( "Open ShaderGraph Project in text editor", "common/edit.png", OpenShaderGraphProjectTxt );
		debug.AddSeparator();

		RefreshRecentFiles();

		var view = MenuBar.AddMenu( "View" );
		view.AboutToShow += () => OnViewMenu( view );
	}

	[Shortcut( "editor.quit", "CTRL+Q" )]
	void Quit()
	{
		Close();
	}

	void RefreshRecentFiles()
	{
		_recentFilesMenu.Enabled = _recentFiles.Count > 0;

		_recentFilesMenu.Clear();

		_recentFilesMenu.AddOption( "Clear recent files", null, ClearRecentFiles )
			.StatusTip = "Clear recent files";

		_recentFilesMenu.AddSeparator();

		const int maxFilesToDisplay = 10;
		int fileCount = 0;

		for ( int i = _recentFiles.Count - 1; i >= 0; i-- )
		{
			if ( fileCount >= maxFilesToDisplay )
				break;

			var filePath = _recentFiles[i];

			_recentFilesMenu.AddOption( $"{++fileCount} - {filePath}", null, () => PromptSave( () => Open( filePath ) ) )
				.StatusTip = $"Open {filePath}";
		}
	}

	private void OnViewMenu( Menu view )
	{
		view.Clear();
		view.AddOption( "Restore To Default", "settings_backup_restore", ResetLayout );
		view.AddSeparator();

		foreach ( var dock in DockManager.DockTypes )
		{
			var o = view.AddOption( dock.Title, dock.Icon );
			o.Checkable = true;
			o.Checked = DockManager.IsDockOpen( dock.Title );
			o.Toggled += ( b ) => DockManager.SetDockState( dock.Title, b );
		}

		view.AddSeparator();

		var style = view.AddOption( "Grid-Aligned Wires", "turn_sharp_right" );
		style.Checkable = true;
		style.Checked = ShaderGraphPlusView.EnableGridAlignedWires;
		style.Toggled += b => ShaderGraphPlusView.EnableGridAlignedWires = b;

	}

	private void ClearRecentFiles()
	{
		if ( _recentFiles.Count == 0 )
			return;

		_recentFiles.Clear();

		RefreshRecentFiles();

		SaveRecentFiles();
	}

	private void AddToRecentFiles( string filePath )
	{
		filePath = filePath.ToLower();

		// If file is already recent, remove it so it'll become the most recent
		if ( _recentFiles.Contains( filePath ) )
		{
			_recentFiles.RemoveAll( x => x == filePath );
		}

		_recentFiles.Add( filePath );

		RefreshRecentFiles();
		SaveRecentFiles();
	}

	private void SaveRecentFiles()
	{
		Editor.FileSystem.Temporary.WriteJson( "shadergraphplus_recentfiles.json", _recentFiles );
	}

	private void PromptSave( Action action )
	{
		if ( !_dirty )
		{
			action?.Invoke();
			return;
		}

		var confirm = new PopupWindow(
			"Save Current Graph", "The open graph has unsaved changes. Would you like to save now?", "Cancel",
			new Dictionary<string, Action>()
			{
				{ "No", () => action?.Invoke() },
				{ "Yes", () => { if ( SaveInternal( false ) ) action?.Invoke(); } }
			}
		);

		confirm.Show();
	}

	[Shortcut( "editor.new", "CTRL+N" )]
	public void New()
	{
		PromptSave( CreateNew );
	}

	public void CreateNew()
	{
		Selection.Clear();

		_asset = null;
		_graph = new()
		{
			Title = "untitled"
		};
		_dirty = false;

		// Must be done before setting _graphView.Graph and _blackboardView.Graph
		// or else some nodes, namely the 'Result' node may break valid inputs upon it getting initialized via GraphView.RebuildFromGraph().
		LoadShaderTypeInfo();

		_graphView.Graph = _graph;
		_blackboardView.Graph = _graph;

		UpdateTitle();

		_preview.Model = null;
		_preview.Tint = Color.White;
		_undoStack.Clear();
		_undoHistory.History = _undoStack.Names;
		_generatedCode = "";
		_generatedCodeTextView.Value = "";
		Selection.Set( _graph );

		_output.ClearErrors();
		_output.ClearWarnings();

		if ( !IsSubgraph )
		{
			var result = _graphView.CreateNewNode( _graphView.FindNodeType( typeof( Result ) ), 0 );
			_graphView.Scale = 1;
			_graphView.CenterOn( result.Size * 0.5f );
		}
		else
		{
			//var result = _graphView.CreateNewNode( _graphView.FindNodeType( typeof( SubgraphOutput ) ), 0 );
			//var parameter = _blackboardView.CreateNewParameter( _graphView.FindParameterType( typeof( Float3SubgraphOutputParameter ) ) ) as Float3SubgraphOutputParameter;
			//
			//parameter.Preview = SubgraphOutputPreviewType.Albedo;
			//
			//var subgraphOutput = result.Node as SubgraphOutput;
			//subgraphOutput.ParameterIdentifier = parameter.Identifier;
			//
			//_graphView.Scale = 1;
			//_graphView.CenterOn( result.Size * 0.5f );
		}

		ClearAttributes();
		RestoreShader();
	}

	private void ClearAttributes()
	{
		_boolAttributes.Clear();
		_intAttributes.Clear();
		_floatAttributes.Clear();
		_float2Attributes.Clear();
		_float3Attributes.Clear();
		_float4Attributes.Clear();
		_textureAttributes.Clear();
		_samplerStateAttributes.Clear();
		_dynamicComboIntAttributes.Clear();
		_shaderFeatures.Clear();

		_preview?.ClearAttributes();
	}

	public void Open()
	{
		var fd = new FileDialog( null )
		{
			Title = $"Open {FileType}",
			DefaultSuffix = $".{FileExtension}"
		};

		fd.SetNameFilter( $"{FileType} ( *.{FileExtension})" );

		if ( !fd.Execute() )
			return;

		PromptSave( () => Open( fd.SelectedFile ) );
	}

	public void Open( string path, bool addToPath = true )
	{
		var asset = AssetSystem.FindByPath( path );

		if ( asset == null )
			return;

		if ( asset == _asset )
		{
			Focus();
			return;
		}

		var graph = JsonSerializer.Deserialize<ShaderGraphPlus>( System.IO.File.ReadAllText( path ), ShaderGraphPlus.SerializerOptions() );
		graph.Path = asset.RelativePath;
		graph.IsSubgraph = IsSubgraph;

		if ( !graph.IsSubgraph )
		{
			graph.Title = asset.Name;
		}

		_preview.Model = string.IsNullOrWhiteSpace( graph.Model ) ? null : Model.Load( graph.Model );
		_preview.LoadSettings( graph.PreviewSettings );

		Selection.Clear();

		_asset = asset;
		_graph = graph;
		_dirty = false;

		// Must be done before setting _graphView.Graph and _blackboardView.Graph
		// or else some nodes, namely the 'Result' node may break valid inputs upon it getting initialized via GraphView.RebuildFromGraph().
		LoadShaderTypeInfo();

		_graphView.Graph = _graph;
		_blackboardView.Graph = _graph;

		UpdateTitle();

		_undoStack.Clear();
		_undoHistory.History = _undoStack.Names;
		_generatedCode = "";
		_generatedCodeTextView.Value = "";
		Selection.Set( _graph );

		if ( addToPath )
			AddFileHistory( path );

		_output.ClearErrors();
		_output.ClearWarnings();

		var center = Vector2.Zero;
		var resultNode = graph.Nodes.OfType<BaseResult>().FirstOrDefault();
		if ( resultNode != null )
		{
			var nodeUI = _graphView.FindNode( resultNode );
			if ( nodeUI.IsValid() )
			{
				center = nodeUI.Position + nodeUI.Size * 0.5f;
			}
		}

		_graphView.Scale = 1;
		_graphView.CenterOn( center );
		_graphView.RestoreViewFromCookie();

		ClearAttributes();

		AddToRecentFiles( path );

		GeneratePreviewCode();

		var generatedShaderPath = System.IO.Path.ChangeExtension( _asset.AbsolutePath, ".shader" );

		if ( System.IO.Path.Exists( generatedShaderPath ) )
		{
			_generatedCodeTextView.Value = System.IO.File.ReadAllText( generatedShaderPath );
		}
		else
		{
			DockManager.RaiseDock( "Output" );
		}

	}

	private void LoadShaderTypeInfo()
	{
		if ( _graph is null ) return;

		if ( _graph.HasTemplate )
		{
			var templateAsset = AssetSystem.FindByPath( _graph.ShaderType );

			_shaderTemplate = new ShaderTemplateResource();

			if ( _shaderTemplate.Deserialize( System.IO.File.ReadAllText( templateAsset.AbsolutePath ), System.IO.Path.GetFileName( templateAsset.AbsolutePath ) ) )
			{
				_graph.ShaderTypeInfo = _shaderTemplate;
				_graph.ValidateShaderTypeInfo();
			}
			else
			{
				_shaderTemplate = null;
				_graph.ShaderTypeInfo = new ShaderTemplate.ShaderTypeInfo();
			}
		}
		else
		{
			_shaderTemplate = null;

			_graph.ShaderTypeInfo = _graph.ShaderType switch
			{
				"Surface" => ShaderTemplate.SurfaceShaderTypeInfo,
				"Sky" => ShaderTemplate.SkyShaderTypeInfo,
				"PostProcess" => ShaderTemplate.PostProcessShaderTypeInfo,
				_ => ShaderTemplate.SurfaceShaderTypeInfo,
			};

			_graph.ValidateShaderTypeInfo();
		}
	}

	[Shortcut( "editor.save-as", "CTRL+SHIFT+S" )]
	public void SaveAs()
	{
		SaveInternal( true );
	}

	[Shortcut( "editor.save", "CTRL+S" )]
	public void Save()
	{
		SaveInternal( false );
	}

	private void AddFileHistory( string path )
	{
		var lastFileHistory = _fileHistory.LastOrDefault();
		if ( _fileHistoryPosition < _fileHistory.Count - 1 )
		{
			_fileHistory.RemoveRange( _fileHistoryPosition + 1, _fileHistory.Count - _fileHistoryPosition - 1 );
		}
		if ( path != lastFileHistory )
			_fileHistory.Add( path );
		_fileHistoryPosition = _fileHistory.Count - 1;

		UpdateFileHistoryButtons();
	}

	private void FileHistoryForward()
	{
		if ( _fileHistoryPosition < _fileHistory.Count - 1 )
		{
			_fileHistoryPosition++;
			PromptSave( () =>
			{
				Open( _fileHistory[_fileHistoryPosition], false );
				UpdateFileHistoryButtons();
			} );
		}
	}

	private void FileHistoryBack()
	{
		if ( _fileHistoryPosition > 0 )
		{
			_fileHistoryPosition--;
			PromptSave( () =>
			{
				Open( _fileHistory[_fileHistoryPosition], false );
				UpdateFileHistoryButtons();
			} );
		}
	}

	private void FileHistoryHome()
	{
		if ( _fileHistory.Count == 0 ) return;
		PromptSave( () =>
		{
			Open( _fileHistory.First() );
			UpdateFileHistoryButtons();
		} );
	}

	private void UpdateFileHistoryButtons()
	{
		_fileHistoryForward.Enabled = _fileHistoryPosition < _fileHistory.Count - 1;
		_fileHistoryBack.Enabled = _fileHistoryPosition > 0;
		_fileHistoryHome.Enabled = _asset.Path != _fileHistory.FirstOrDefault();
	}

	private bool SaveInternal( bool saveAs )
	{
		var savePath = _asset == null || saveAs ? GetSavePath() : _asset.AbsolutePath;
		if ( string.IsNullOrWhiteSpace( savePath ) )
			return false;

		_preview.SaveSettings( _graph.PreviewSettings );

		if ( !IsSubgraph )
		{
			_graph.Title = Path.GetFileNameWithoutExtension( savePath );
		}

		// Write serialized graph to asset file
		System.IO.File.WriteAllText( savePath, JsonSerializer.Serialize( _graph, ShaderGraphPlus.SerializerOptions( true ) ) );

		if ( saveAs )
		{
			// If we're saving as, we want to register the new asset
			_asset = null;
		}

		// Register asset if we haven't already
		_asset ??= AssetSystem.RegisterFile( savePath );

		if ( _asset == null )
		{
			SGPLogger.Warning( $"Unable to register asset {savePath}" );

			return false;
		}

		MainAssetBrowser.Instance?.Local.UpdateAssetList();

		_dirty = false;

		UpdateTitle();

		if ( IsSubgraph )
		{
			Compile();

			_generatedCodeTextView.Value = _generatedCode;
		}
		else
		{
			// The graph's Slang shader beside it, name.shader: a surface, or a standalone module for post-processing. The surface's
			// struct is named like an identifier whatever the file is called (SurfaceName)
			var shaderPath = System.IO.Path.ChangeExtension( savePath, ".shader" );

			var code = GenerateShaderCode();

			if ( string.IsNullOrWhiteSpace( code ) )
				return false;

			// The VFX shader the graph wrote before it emitted Slang is replaced; one written by hand is left alone
			if ( !ClaimShaderPath( shaderPath ) )
				return false;

			_generatedCodeTextView.Value = code;

			// Write generated shader to file
			if ( System.IO.File.Exists( shaderPath ) )
			{
				FileInfo fileInfo = new FileInfo( shaderPath );

				if ( !fileInfo.IsReadOnly )
				{
					// Write generated shader to file
					System.IO.File.WriteAllText( shaderPath, code );
					RemoveGeneratedSlang( System.IO.Path.ChangeExtension( savePath, ".slang" ) );
				}
				else
				{
					SGPLogger.Warning( $"Asset at path \"{_asset.Path}\" is read only!" );
				}
			}
			else
			{
				// Write generated shader to file
				System.IO.File.WriteAllText( shaderPath, code );
				RemoveGeneratedSlang( System.IO.Path.ChangeExtension( savePath, ".slang" ) );
			}

		}

		// Write generated post processing class to file within the current projects code folder.
		/*
		if ( _graph.ShaderDomain is ShaderDomain.PostProcess )
		{
			// If the post processing class code is blank, dont bother writing the file to disk.
			if ( !string.IsNullOrWhiteSpace( _postProcessingClassCode ) )
			{
				WritePostProcessingShaderClass( _postProcessingClassCode );
			}
		}
		*/

		AddToRecentFiles( savePath );

		EditorEvent.Run( ShaderGraphPlusGlobals.EditorEvents.SubgraphUpdate, _asset.RelativePath );

		return true;
	}

	private void UpdateTitle()
	{
		WindowTitle = $"Shader Graph Plus - {_asset?.Path ?? "untitled"}{(_dirty ? "*" : "")}";
	}

	private void WritePostProcessingShaderClass( string classCode )
	{
		var path = System.IO.Directory.CreateDirectory( $"{Utilities.Path.GetProjectCodePath()}/Components/PostProcessing" );

		File.WriteAllText( Path.Combine( path.FullName, $"{_asset.Name}_PostProcessing.cs" ), classCode );
	}

	private string GetSavePath()
	{
		var fd = new FileDialog( null )
		{
			Title = $"Save {FileType}",
			DefaultSuffix = $".{FileExtension}"
		};

		fd.SelectFile( $"untitled.{FileExtension}" );
		fd.SetFindFile();
		fd.SetModeSave();
		fd.SetNameFilter( $"{FileType} (*.{FileExtension})" );
		if ( !fd.Execute() )
			return null;

		return fd.SelectedFile;
	}

	public void CreateUI()
	{
		void AddDock( string title, string icon, Widget widget )
		{
			DockManager.RegisterDockType( new() { Title = title, Icon = icon, Area = DockArea.Hidden, CreateAction = () => widget } );
			DockManager.AddDock( title, icon, widget, DockArea.Hidden ).MinimumSizeFromContent = true;
		}

		BuildMenuBar();

		_graphCanvas = new Widget( this ) { WindowTitle = $"{(_asset != null ? _asset.Name : "untitled")}{(_dirty ? "*" : "")}" };
		_graphCanvas.Name = "Graph";
		_graphCanvas.SetWindowIcon( "account_tree" );
		_graphCanvas.Layout = Layout.Column();

		var graphToolBar = new ToolBar( _graphCanvas, "GraphToolBar" );
		graphToolBar.SetIconSize( 16 );
		_fileHistoryBack = graphToolBar.AddOption( null, "arrow_back" );
		_fileHistoryForward = graphToolBar.AddOption( null, "arrow_forward" );
		graphToolBar.AddSeparator();
		_fileHistoryHome = graphToolBar.AddOption( null, "common/home.png" );
		_fileHistoryBack.Triggered += FileHistoryBack;
		_fileHistoryForward.Triggered += FileHistoryForward;
		_fileHistoryHome.Triggered += FileHistoryHome;
		_fileHistoryBack.Enabled = false;
		_fileHistoryForward.Enabled = false;
		_fileHistoryHome.Enabled = false;

		var stretcher = new Widget( graphToolBar );
		stretcher.Layout = Layout.Row();
		stretcher.Layout.AddStretchCell( 1 );
		graphToolBar.AddWidget( stretcher );

		graphToolBar.AddWidget( new GamePerformanceBar( () => (1000.0f / PerformanceStats.LastSecond.FrameAvg).ToString( "n0" ) + "fps" ) { ToolTip = "Frames Per Second Average" } );
		graphToolBar.AddWidget( new GamePerformanceBar( () => PerformanceStats.LastSecond.FrameAvg.ToString( "0.00" ) + "ms" ) { ToolTip = "Frame Time Average (milliseconds)" } );
		graphToolBar.AddWidget( new GamePerformanceBar( () => PerformanceStats.ApproximateProcessMemoryUsage.FormatBytes() ) { ToolTip = "Approximate Memory Usage" } );

		_graphCanvas.Layout.Add( graphToolBar );

		_blackboardCanvas = new Widget( this ) { WindowTitle = $"Blackboard" };
		_blackboardCanvas.Name = "Blackboard";
		_blackboardCanvas.SetWindowIcon( "list" );
		_blackboardCanvas.Layout = Layout.Row();
		_blackboardCanvas.Layout.Spacing = 8;
		_blackboardCanvas.Layout.Margin = 4;

		_blackboardView = new BlackboardView( this );
		_blackboardView.Graph = _graph;
		_blackboardView.OnDirty += ( evaluate ) => SetDirty( evaluate );
		_blackboardView.OnParameterNodesDeleted += () =>
		{
			_graphView.RebuildFromGraph();
		};
		_blackboardCanvas.Layout.Add( _blackboardView, 1 );

		_graphView = new ShaderGraphPlusView( _graphCanvas, this, _blackboardView );
		_graphView.BilinearFiltering = false;

		var nodeTypes = EditorTypeLibrary.GetTypes<ShaderNodePlus>()
			.Where( x => !x.IsAbstract && !x.HasAttribute<HideAttribute>() ).OrderBy( x => x.Name );

		var blackboardParameterTypes = EditorTypeLibrary.GetTypes<BlackboardParameter>()
			.Where( x => !x.IsAbstract ).OrderBy( x => x.Name );

		foreach ( var type in nodeTypes )
		{
			_graphView.AddNodeType( type );
		}

		foreach ( var type in blackboardParameterTypes )
		{
			_graphView.AddParameterType( type );
			_blackboardView.AddParameterType( type );
		}

		var subgraphs = AssetSystem.All.Where( x => x.Path.EndsWith( $".{ShaderGraphPlusGlobals.SubgraphAssetTypeExtension}", StringComparison.OrdinalIgnoreCase ) );
		foreach ( var subgraph in subgraphs )
		{
			// Skip any _c compiled subgraph files.
			if ( subgraph.CanRecompile )
			{
				_graphView.AddNodeType( subgraph.Path );
			}
		}

		_graphView.Graph = _graph;
		_graphView.OnChildValuesChanged += ( w ) => SetDirty();
		_graphCanvas.Layout.Add( _graphView, 1 );

		_output = new Output( this );
		_output.OnNodeSelected += ( node ) =>
		{
			var nodeUI = _graphView.SelectNode( node );

			_graphView.Scale = 1;
			_graphView.CenterOn( nodeUI.Center );
		};

		_preview = new PreviewPanel( this, _graph.Model )
		{
			OnModelChanged = ( model ) => _graph.Model = model?.Name
		};

		foreach ( var value in _samplerStateAttributes )
		{
			_preview.SetAttribute( value.Key, value.Value );
		}

		foreach ( var value in _textureAttributes )
		{
			_preview.SetAttribute( value.Key, value.Value );
		}


		foreach ( var value in _float4Attributes )
		{
			_preview.SetAttribute( value.Key, value.Value );
		}

		foreach ( var value in _float3Attributes )
		{
			_preview.SetAttribute( value.Key, value.Value );
		}

		foreach ( var value in _float2Attributes )
		{
			_preview.SetAttribute( value.Key, value.Value );
		}

		foreach ( var value in _floatAttributes )
		{
			_preview.SetAttribute( value.Key, value.Value );
		}

		foreach ( var value in _boolAttributes )
		{
			_preview.SetAttribute( value.Key, value.Value );
		}

		foreach ( var value in _dynamicComboIntAttributes )
		{
			_preview.SetDynamicCombo( value.Key, value.Value );
		}

		foreach ( var value in _shaderFeatures )
		{
			_preview.SetFeature( value.Key, value.Value );
		}

		Selection.OnItemAdded += ( x ) =>
		{
			_properties.Target = x;
		};
		Selection.OnItemRemoved += OnDeselected;

		_properties = new Properties( this );
		_properties.Target = _graph;
		_properties.PropertyUpdated += OnPropertyUpdated;

		_undoHistory = new UndoHistory( this, _undoStack );
		_undoHistory.OnUndo = Undo;
		_undoHistory.OnRedo = Redo;
		_undoHistory.OnHistorySelected = SetUndoLevel;

		_palette = new PaletteWidget( this, IsSubgraph );
		_generatedCodeTextView = new TextEditAreaWidget( this, "Generated Code", "" );

		if ( _centralDock is null )
		{
			_centralDock = DockManager.SetCentralWidget( _graphCanvas );
		}
		else
		{
			var previous = _centralDock.Widget;
			_centralDock.Widget = _graphCanvas;
			previous.Destroy();
		}

		AddDock( "Preview", "photo", _preview );
		AddDock( "Properties", "edit", _properties );
		AddDock( "Output", "notes", _output );
		AddDock( "Blackboard", "format_list_bulleted", _blackboardCanvas );

		if ( EditorTypeLibrary.Create( "ConsoleWidget", typeof( Widget ), new[] { this } ) is Widget console )
			AddDock( "Console", "text_snippet", console );

		AddDock( "Undo History", "history", _undoHistory );
		AddDock( "Palette", "palette", _palette );
		AddDock( "Generated Code", "text_snippet", _generatedCodeTextView );

		DockManager.RaiseDock( "Output" );

		Compile();
	}

	protected override void BuildDefaultLayout()
	{
		var preview = DockManager.OpenDock( "Preview", DockArea.Left );
		DockManager.SetSplitterProportions( preview, 0.2f, 0.8f );

		var properties = DockManager.OpenDock( "Properties", DockArea.Bottom, preview );
		var output = DockManager.OpenDock( "Output", DockArea.Bottom, _centralDock );

		var blackboard = DockManager.OpenDock( "Blackboard", DockArea.Right, output );
		DockManager.OpenDock( "Console", DockArea.Center, output );
		DockManager.OpenDock( "Undo History", DockArea.Center, output );
		DockManager.OpenDock( "Palette", DockArea.Center, output );
		DockManager.OpenDock( "Generated Code", DockArea.Center, output );

		DockManager.SetSplitterProportions( _centralDock, 0.68f, 0.32f );
		DockManager.SetSplitterProportions( properties, 0.68f, 0.68f );
		DockManager.SetSplitterProportions( output, 0.75f, 0.25f );
		DockManager.SetSplitterProportions( blackboard, 0.62f, 0.38f );


		DockManager.RaiseDock( "Output" );
		DockManager.RaiseDock( "Blackboard" );
	}

	private void OnPropertyUpdated( SerializedProperty serializedProperty )
	{
		_preview.PostProcessing = _graph.Domain == ShaderDomain.PostProcess;

		if ( _properties.Target is BaseNodePlus node )
		{
			_graphView.UpdateNode( node );
		}

		// Reload shader template
		if ( _properties.Target is ShaderGraphPlus && serializedProperty.IsPropertyName( nameof( ShaderGraphPlus.ShaderType ) ) )
		{
			LoadShaderTypeInfo();
		}

		var shouldEvaluate = _properties.Target is not CommentNode;
		SetDirty( shouldEvaluate );
	}

	protected override bool OnClose()
	{
		if ( !_dirty )
		{
			return true;
		}

		var confirm = new PopupWindow(
			"Save Current Graph", "The open graph has unsaved changes. Would you like to save now?", "Cancel",
			new Dictionary<string, Action>()
			{
				{ "No", () => { _dirty = false; Close(); } },
				{ "Yes", () => { if ( SaveInternal( false ) ) Close(); } }
			}
		);

		confirm.Show();

		return false;
	}

	// For Development iteration only
	/*
	[EditorEvent.Hotload]
	public void OnHotload()
	{
		DockManager.Clear();
		MenuBar.Clear();

		CreateUI();
		Compile();

		_preview3D.LoadSettings( _graph.PreviewSettings );
	}
	*/

	[Event( ShaderGraphPlusGlobals.EditorEvents.SubgraphUpdate )]
	internal void OnSubgraphUpdate( string updatedPath )
	{
		foreach ( var node in _graph.Nodes )
		{
			if ( node is SubgraphNode subgraphNode )
			{
				subgraphNode.Subgraph = null;
				subgraphNode.OnNodeCreated();
			}
		}

		GeneratePreviewCode();
	}

	[Event( ShaderGraphPlusGlobals.EditorEvents.ShaderTemplateUpdate )]
	internal void OnShaderTemplateUpdate( string templatePath )
	{
		if ( _graph.HasTemplate && _graph.ShaderType == templatePath )
		{
			LoadShaderTypeInfo();
			SetDirty();
		}
	}
}
