using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Loads the mesh data that drop rays and sauce marks share.</summary>
    internal sealed class SprayMeshData
    {
        #region State
        internal readonly List<Vector3> Vertices;
        internal readonly Vector2[] UV;
        internal readonly SprayTriangle[] Faces;

        #endregion
        #region Methods
        /// <summary>Reads the mesh once. In a build, meshes without a CPU copy are read from their graphics buffers.</summary>
        /// <param name="mesh">Imported mesh or baked skin pose.</param>
        internal SprayMeshData(Mesh mesh)
        {
            Vertices = new List<Vector3>(mesh.vertexCount);
            UV = mesh.HasVertexAttribute(VertexAttribute.TexCoord0) ? new Vector2[mesh.vertexCount] : Array.Empty<Vector2>();
            byte[] indices;
#if UNITY_EDITOR
            using (Mesh.MeshDataArray snapshot = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh))
                indices = ReadSnapshot(snapshot[0], mesh.indexFormat);
#else
            if (mesh.isReadable)
            {
                using Mesh.MeshDataArray snapshot = Mesh.AcquireReadOnlyMeshData(mesh);
                indices = ReadSnapshot(snapshot[0], mesh.indexFormat);
            }
            else
                indices = ReadGraphics(mesh);
#endif
            Faces = ReadFaces(mesh, indices);
        }

        /// <summary>Uses Unity's format conversion for CPU-accessible vertex channels.</summary>
        /// <param name="data">Read-only mesh snapshot.</param>
        /// <param name="format">Storage width of each index.</param>
        /// <returns>Raw index bytes used to build the triangle list.</returns>
        private byte[] ReadSnapshot(Mesh.MeshData data, IndexFormat format)
        {
            ReadPositions(data);
            if (UV.Length > 0)
            {
                using NativeArray<Vector2> coordinates = new NativeArray<Vector2>(UV.Length, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
                data.GetUVs(0, coordinates);
                coordinates.CopyTo(UV);
            }
            return format == IndexFormat.UInt16 ? data.GetIndexData<ushort>().Reinterpret<byte>(sizeof(ushort)).ToArray()
                : data.GetIndexData<uint>().Reinterpret<byte>(sizeof(uint)).ToArray();
        }

        /// <summary>Updates the vertex positions after a new bake. UVs and triangle indices stay valid.</summary>
        /// <param name="mesh">Current readable pose from BakeMesh.</param>
        internal void RefreshPositions(Mesh mesh)
        {
            if (mesh.GetVertexAttributeFormat(VertexAttribute.Position) == VertexAttributeFormat.Float32)
                mesh.GetVertices(Vertices);
            else
            {
                using Mesh.MeshDataArray snapshot = Mesh.AcquireReadOnlyMeshData(mesh);
                ReadPositions(snapshot[0]);
            }
        }

        /// <summary>Converts positions to Vector3 for the triangle tree.</summary>
        /// <param name="data">Mesh data containing the current positions.</param>
        private void ReadPositions(Mesh.MeshData data)
        {
            Vertices.Clear();
            using NativeArray<Vector3> positions = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            data.GetVertices(positions);
            foreach (Vector3 position in positions)
                Vertices.Add(position);
        }

        /// <summary>Reads positions and UVs from graphics buffers when the build has no CPU copy of the mesh.</summary>
        /// <param name="mesh">Mesh that owns the graphics buffers.</param>
        /// <returns>Raw index bytes used to build the triangle list.</returns>
        private byte[] ReadGraphics(Mesh mesh)
        {
            int positionStream = mesh.GetVertexAttributeStream(VertexAttribute.Position);
            using GraphicsBuffer vertexBuffer = mesh.GetVertexBuffer(positionStream);
            using GraphicsBuffer indexBuffer = mesh.GetIndexBuffer();
            byte[] positions = Copy(vertexBuffer);
            int offset = mesh.GetVertexAttributeOffset(VertexAttribute.Position);
            int stride = mesh.GetVertexBufferStride(positionStream);
            VertexAttributeFormat format = mesh.GetVertexAttributeFormat(VertexAttribute.Position);
            int step = ComponentWidth(format);
            for (int vertex = 0; vertex < mesh.vertexCount; vertex++, offset += stride)
                Vertices.Add(new Vector3(Component(positions, offset, format), Component(positions, offset + step, format),
                    Component(positions, offset + step * 2, format)));

            // UVs can share the position buffer or come from a separate stream.
            if (UV.Length > 0)
            {
                int uvStream = mesh.GetVertexAttributeStream(VertexAttribute.TexCoord0);
                using GraphicsBuffer uvBuffer = uvStream != positionStream ? mesh.GetVertexBuffer(uvStream) : null;
                byte[] coordinates = uvBuffer != null ? Copy(uvBuffer) : positions;
                offset = mesh.GetVertexAttributeOffset(VertexAttribute.TexCoord0);
                stride = mesh.GetVertexBufferStride(uvStream);
                format = mesh.GetVertexAttributeFormat(VertexAttribute.TexCoord0);
                step = ComponentWidth(format);
                bool hasY = mesh.GetVertexAttributeDimension(VertexAttribute.TexCoord0) > 1;
                for (int vertex = 0; vertex < UV.Length; vertex++, offset += stride)
                    UV[vertex] = new Vector2(Component(coordinates, offset, format), hasY ? Component(coordinates, offset + step, format) : 0f);
            }
            return Copy(indexBuffer);
        }

        /// <summary>Reads one graphics buffer into a byte array.</summary>
        /// <param name="buffer">Mesh-owned vertex or index buffer.</param>
        /// <returns>Bytes in the buffer's original layout.</returns>
        private static byte[] Copy(GraphicsBuffer buffer)
        {
            if (buffer == null)
                throw new InvalidOperationException("The mesh has no graphics buffer for this channel.");
            byte[] bytes = new byte[buffer.count * buffer.stride];
            buffer.GetData(bytes);
            return bytes;
        }

        /// <summary>Returns the distance between components of a packed vertex attribute.</summary>
        /// <param name="format">Graphics buffer component format.</param>
        /// <returns>Component width in bytes.</returns>
        private static int ComponentWidth(VertexAttributeFormat format) => format switch
        {
            VertexAttributeFormat.Float32 or VertexAttributeFormat.UInt32 or VertexAttributeFormat.SInt32 => 4,
            VertexAttributeFormat.Float16 or VertexAttributeFormat.UNorm16 or VertexAttributeFormat.SNorm16
                or VertexAttributeFormat.UInt16 or VertexAttributeFormat.SInt16 => 2,
            _ => 1
        };

        /// <summary>Decodes a component using the same normalized ranges as the graphics pipeline.</summary>
        /// <param name="bytes">Vertex data.</param>
        /// <param name="offset">Byte offset of the component.</param>
        /// <param name="format">Format used to store the component.</param>
        /// <returns>Component converted to a float.</returns>
        private static float Component(byte[] bytes, int offset, VertexAttributeFormat format) => format switch
        {
            VertexAttributeFormat.Float32 => BitConverter.ToSingle(bytes, offset),
            VertexAttributeFormat.Float16 => Mathf.HalfToFloat(BitConverter.ToUInt16(bytes, offset)),
            VertexAttributeFormat.UNorm8 => bytes[offset] / 255f,
            VertexAttributeFormat.SNorm8 => Mathf.Max(-1f, (sbyte)bytes[offset] / 127f),
            VertexAttributeFormat.UNorm16 => BitConverter.ToUInt16(bytes, offset) / 65535f,
            VertexAttributeFormat.SNorm16 => Mathf.Max(-1f, BitConverter.ToInt16(bytes, offset) / 32767f),
            VertexAttributeFormat.UInt16 => BitConverter.ToUInt16(bytes, offset),
            VertexAttributeFormat.SInt16 => BitConverter.ToInt16(bytes, offset),
            VertexAttributeFormat.UInt32 => BitConverter.ToUInt32(bytes, offset),
            VertexAttributeFormat.SInt32 => BitConverter.ToInt32(bytes, offset),
            VertexAttributeFormat.SInt8 => (sbyte)bytes[offset],
            _ => bytes[offset]
        };

        /// <summary>Builds the triangle list for the ray test. Splits quads and keeps each face's material slot.</summary>
        /// <param name="mesh">Mesh with the ranges for each submesh.</param>
        /// <param name="indices">Source index buffer.</param>
        /// <returns>Faces that the drop ray can test.</returns>
        private static SprayTriangle[] ReadFaces(Mesh mesh, byte[] indices)
        {
            List<SprayTriangle> faces = new List<SprayTriangle>();
            bool shortIndices = mesh.indexFormat == IndexFormat.UInt16;
            // Lines and points have no face for a drop to hit.
            for (int slot = 0; slot < mesh.subMeshCount; slot++)
            {
                SubMeshDescriptor submesh = mesh.GetSubMesh(slot);
                int corners = submesh.topology switch { MeshTopology.Triangles => 3, MeshTopology.Quads => 4, _ => 0 };
                if (corners == 0)
                    continue;
                int end = submesh.indexStart + submesh.indexCount;
                for (int index = submesh.indexStart; index + corners <= end; index += corners)
                {
                    int a = Index(indices, index, shortIndices) + submesh.baseVertex;
                    int b = Index(indices, index + 1, shortIndices) + submesh.baseVertex;
                    int c = Index(indices, index + 2, shortIndices) + submesh.baseVertex;
                    faces.Add(new SprayTriangle(a, b, c, slot));
                    if (corners == 4)
                        faces.Add(new SprayTriangle(a, c, Index(indices, index + 3, shortIndices) + submesh.baseVertex, slot));
                }
            }
            return faces.ToArray();
        }

        /// <summary>Reads an index in the mesh's selected index width.</summary>
        /// <param name="indices">Packed index buffer.</param>
        /// <param name="index">Index position.</param>
        /// <param name="shortIndices">Whether the asset uses 16-bit indices.</param>
        /// <returns>Vertex index relative to the submesh base.</returns>
        private static int Index(byte[] indices, int index, bool shortIndices) => shortIndices
            ? BitConverter.ToUInt16(indices, index * sizeof(ushort)) : (int)BitConverter.ToUInt32(indices, index * sizeof(uint));
        #endregion
    }
}
