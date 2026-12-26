using Godot;

namespace HorseGame.Nature;

/// <summary>Rain, petals, leaves: small sheets that are all round the camera, wherever it goes. Only their shader knows the places.</summary>
public static class Falling
{
	private static readonly Aabb Everywhere = new(Vector3.One * -2000, Vector3.One * 4000);

	/// <summary>Many small sheets, each with three random numbers for the shader in CUSTOM0.</summary>
	public static MeshInstance3D Specks(string shader, int count)
	{
		var rng = Core.Rng.Stream(0, shader);
		var (points, uvs, seeds) = (new Vector3[count * 6], new Vector2[count * 6], new float[count * 24]);
		Vector2[] corners = [Vector2.Zero, new(1, 0), Vector2.One, Vector2.Zero, Vector2.One, new(0, 1)];
		for (var i = 0; i < count; i++)
		{
			var (x, y, z) = ((float)rng.Next(), (float)rng.Next(), (float)rng.Next());
			for (var k = 0; k < 6; k++)
			{
				uvs[i * 6 + k] = corners[k];
				(seeds[(i * 6 + k) * 4], seeds[(i * 6 + k) * 4 + 1], seeds[(i * 6 + k) * 4 + 2]) = (x, y, z);
			}
		}
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		(arrays[(int)Mesh.ArrayType.Vertex], arrays[(int)Mesh.ArrayType.TexUV], arrays[(int)Mesh.ArrayType.Custom0]) = (points, uvs, seeds);
		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, (Mesh.ArrayFormat)((int)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift));
		return Put(mesh, shader);
	}

	/// <summary>A mesh that its shader keeps round the camera.</summary>
	public static MeshInstance3D Put(ArrayMesh mesh, string shader)
	{
		mesh.CustomAabb = Everywhere;
		return new MeshInstance3D { Mesh = mesh, MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>(shader) }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
	}
}
