namespace StorybrewScripts;

using System;
using System.Collections.Generic;
using OpenTK;

class Solid3d
{
    internal (int From, int To)[] Edges;
    internal int[][] Faces;
    internal float Scale;
    internal Vector3[] Vertices;

    internal static readonly Solid3d Tetrahedron = make([new(1, 1, 1), new(1, -1, -1), new(-1, 1, -1), new(-1, -1, 1)], 8, .62f);

    internal static readonly Solid3d Octahedron = make([new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1)], 2, 1.05f);

    internal static readonly Solid3d Icosahedron = makeIcosahedron();

    internal static readonly Solid3d Cube = makeCube();

    static Solid3d make(Vector3[] vertices, float edgeLengthSq, float scale)
    {
        var edges = new List<(int From, int To)>();
        for (var i = 0; i < vertices.Length; i++)
        for (var j = i + 1; j < vertices.Length; j++)
            if (MathF.Abs((vertices[i] - vertices[j]).LengthSquared - edgeLengthSq) < .01f)
                edges.Add((i, j));

        var faces = new List<int[]>();
        for (var i = 0; i < vertices.Length; i++)
        for (var j = i + 1; j < vertices.Length; j++)
        for (var k = j + 1; k < vertices.Length; k++)
            if (IsEdge(i, j) && IsEdge(j, k) && IsEdge(i, k))
                faces.Add([i, j, k]);

        return new() { Vertices = vertices, Edges = [.. edges], Faces = [.. faces], Scale = scale };

        bool IsEdge(int a, int b) => edges.Contains((a, b)) || edges.Contains((b, a));
    }

    static Solid3d makeIcosahedron()
    {
        var vertices = new List<Vector3>();
        var phi = (1 + MathF.Sqrt(5)) / 2;
        foreach (var signA in new[] { -1f, 1 })
        foreach (var signB in new[] { -1f, 1 })
        {
            vertices.Add(new(0, signA, signB * phi));
            vertices.Add(new(signA, signB * phi, 0));
            vertices.Add(new(signB * phi, 0, signA));
        }

        return make([.. vertices], 4, .56f);
    }

    static Solid3d makeCube()
    {
        var cube = make([
            new(-1, -1, -1), new(1, -1, -1), new(-1, 1, -1), new(1, 1, -1),
            new(-1, -1, 1), new(1, -1, 1), new(-1, 1, 1), new(1, 1, 1)
        ], 4, .60f);
        cube.Faces = [[0, 1, 3, 2], [4, 5, 7, 6], [0, 1, 5, 4], [2, 3, 7, 6], [0, 2, 6, 4], [1, 3, 7, 5]];
        return cube;
    }
}