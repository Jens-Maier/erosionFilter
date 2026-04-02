namespace originShiftNamespace
{
    using System.Numerics;
    using UnityEngine;

    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))][ExecuteInEditMode]
    public class erosionFilter : MonoBehaviour
    {
        public noise Noise = new noise();

        public int octaves = 5;
        public int multiplier = 25;
        public float amplitude = 1f;
        public float lacunarity = 2f;
        public float persistence = 0.5f;
        public float offsetX = 0f;
        public float offsetY = 0f;
        public float offsetZ = 0f;

        public float normalGizmoScale = 1f;
        public float slopeGizmoScale = 1f;
        public float voronoiGizmoScale;

        float[] slope;
        UnityEngine.Vector3[] gradientVector;
        UnityEngine.Vector2[] gradientVector_xz;


        UnityEngine.Vector3[] vertices;
        UnityEngine.Vector3[] normals;
        UnityEngine.Vector2[] uvs;
        int[] triangles;


        [SerializeField, Min(1)] private int segments = 10;
        [SerializeField] private float size = 10f;

        [HideInInspector]
        public float voronoiScale = 1f;
        [HideInInspector]
        public float voronoiAngle;


        int voronoiGridSize;
        public UnityEngine.Vector2[] cells;
        public UnityEngine.Vector2[] cellCenters;

        // Start is called once before the first execution of Update after the MonoBehaviour is created
        void Start()
        {
            Noise = new noise();

            voronoiCells();

            GenerateMesh();

            if (voronoiScale <= 1f)
            {
                voronoiScale = 1f;
            }
        }

        // Update is called once per frame
        void Update()
        {
            voronoiCells();

            GenerateMesh();

            if (voronoiScale <= 0.5f)
            {
                voronoiScale = 0.5f;
            }
        }

        private float erosionFunction(float height, float slope, UnityEngine.Vector2 coordinate)
        {

            return height;
        }

        private void voronoiCells()
        {
            voronoiGridSize = (int)(size / voronoiScale);
            cells = new UnityEngine.Vector2[voronoiGridSize * voronoiGridSize];
            cellCenters = new UnityEngine.Vector2[voronoiGridSize * voronoiGridSize];
            
            for (int z = 0; z < voronoiGridSize; z++)
            {
                for (int x = 0; x < voronoiGridSize; x++)
                {
                    int index = z * voronoiGridSize + x;
                    cells[index] = new UnityEngine.Vector2((x + 0.5f) * voronoiScale, (z + 0.5f) * voronoiScale);
                }
            }
        }

        private float hash(UnityEngine.Vector2 x)
        {
            float p = UnityEngine.Vector2.Dot(x, new UnityEngine.Vector2(12.9898f, 78.233f));
            UnityEngine.Vector2 v = fract(new UnityEngine.Vector2(Mathf.Sin(p), Mathf.Sin(p))) * 43758.5453f;
            p = 4233.9f * (v.x + 49343.2f *v.y);
            return p - Mathf.Floor(p);
        }

        private static UnityEngine.Vector2 fract(UnityEngine.Vector2 v)
        {
            return new UnityEngine.Vector2(v.x - Mathf.Floor(v.x), v.y - Mathf.Floor(v.y));
        }


        private void GenerateMesh()
        {
            Mesh mesh = new Mesh();

            int vertexCountX = segments + 1;
            int vertexCountZ = segments + 1;

            vertices = new UnityEngine.Vector3[vertexCountX * vertexCountZ];
            normals = new UnityEngine.Vector3[vertexCountX * vertexCountZ];
            uvs = new UnityEngine.Vector2[vertexCountX * vertexCountZ];
            triangles = new int[segments * segments * 6];

            slope = new float[vertexCountX * vertexCountZ];
            gradientVector = new UnityEngine.Vector3[vertexCountX * vertexCountZ];
            gradientVector_xz = new UnityEngine.Vector2[vertexCountX * vertexCountZ];

            float stepX = size / segments;
            float stepZ = size / segments;

            // Generate vertices and UVs
            for (int z = 0; z < vertexCountZ; z++)
            {
                for (int x = 0; x < vertexCountX; x++)
                {
                    int index = z * vertexCountX + x;
                    //public float coherentNoise(float x, float y, float z, int octaves = 5, int multiplier = 25, float amplitude = 1f,     float lacunarity = 2, float persistence = 0.5f)
                    float height = Noise.noiseGenerator.coherentNoise(x * stepX + offsetX, z * stepZ + offsetZ, offsetY, octaves,   multiplier, amplitude, lacunarity, persistence);

                    UnityEngine.Vector2 coordinate = new UnityEngine.Vector2(x * stepX, z * stepZ);
                    vertices[index] = new UnityEngine.Vector3(coordinate.x, height, coordinate.y);
                    uvs[index] = new UnityEngine.Vector2((float)x / segments, (float)z / segments);
                }
            }

            for (int z = 0; z < vertexCountZ; z++)
            {
                for (int x = 0; x < vertexCountX; x++)
                {
                    UnityEngine.Vector3 normal = new UnityEngine.Vector3(0f, 0f, 0f);
                    if (x == 0 || x == vertexCountX - 1 || z == 0 || z == vertexCountZ - 1)
                    {
                        normal = new UnityEngine.Vector3(0f, 1f, 0f);
                    }
                    else
                    {
                        normal -= UnityEngine.Vector3.Cross(vertices[z * vertexCountX + x + 1] - vertices[z * vertexCountX + x], 
                                                            vertices[(z + 1) * vertexCountX + x] - vertices[z * vertexCountX + x]);

                        normal -= UnityEngine.Vector3.Cross(vertices[(z + 1) * vertexCountX + x] - vertices[z * vertexCountX + x], 
                                                            vertices[z * vertexCountX + x - 1] - vertices[z * vertexCountX + x]);

                        normal -= UnityEngine.Vector3.Cross(vertices[z * vertexCountX + x - 1] - vertices[z * vertexCountX + x], 
                                                            vertices[(z - 1) * vertexCountX + x] - vertices[z * vertexCountX + x]);

                        normal -= UnityEngine.Vector3.Cross(vertices[(z - 1) * vertexCountX + x] - vertices[z * vertexCountX + x], 
                                                            vertices[z * vertexCountX + x + 1] - vertices[z * vertexCountX + x]);
                    }

                    // slope[y, x] = Mathd.Sqrt(dv_dtx * dv_dtx + dv_dty * dv_dty)
                    
                    float dv_dtx = UnityEngine.Vector3.Dot(normal, new UnityEngine.Vector3(1f, 0f, 0f));
                    float dv_dtz = UnityEngine.Vector3.Dot(normal, new UnityEngine.Vector3(0f, 0f, 1f));

                    slope[z * vertexCountX + x] = UnityEngine.Vector3.Dot(normal, new UnityEngine.Vector3(dv_dtx, 0f, dv_dtz));
                        
                    gradientVector[z * vertexCountX + x] = new UnityEngine.Vector3(dv_dtx, 0f, dv_dtz);
                    gradientVector_xz[z * vertexCountX + x] = new UnityEngine.Vector2(dv_dtx, dv_dtz);


                    UnityEngine.Vector2 coordinate = new UnityEngine.Vector2(x * stepX, z * stepZ);

                    float height = vertices[z * vertexCountX + x].y;
                    height = erosionFunction(height, slope[z * vertexCountX + x], coordinate);
                    vertices[z * vertexCountX + x].y = height;

                    normals[z * vertexCountX + x] = normal.normalized;
                }
            }




            // Generate triangles
            int triangleIndex = 0;
            for (int z = 0; z < segments; z++)
            {
                for (int x = 0; x < segments; x++)
                {
                    int bottomLeft = z * vertexCountX + x;
                    int bottomRight = bottomLeft + 1;
                    int topLeft = bottomLeft + vertexCountX;
                    int topRight = topLeft + 1;

                    if ((x + z) % 2 == 0)
                    {
                        // First triangle
                        triangles[triangleIndex++] = bottomLeft;
                        triangles[triangleIndex++] = topLeft;
                        triangles[triangleIndex++] = bottomRight;

                        // Second triangle
                        triangles[triangleIndex++] = bottomRight;
                        triangles[triangleIndex++] = topLeft;
                        triangles[triangleIndex++] = topRight;
                    }
                    else
                    {
                        // First triangle
                        triangles[triangleIndex++] = bottomLeft;
                        triangles[triangleIndex++] = topLeft;
                        triangles[triangleIndex++] = topRight;

                        // Second triangle
                        triangles[triangleIndex++] = bottomLeft;
                        triangles[triangleIndex++] = topRight;
                        triangles[triangleIndex++] = bottomRight;
                    }
                }
            }

            int nrTriangles = segments * segments * 2;
            // Calculate normals
            for (int t = 0; t < nrTriangles; t++)
            {
                UnityEngine.Vector3 a = vertices[triangles[3 * t]];
                UnityEngine.Vector3 b = vertices[triangles[3 * t + 1]];
                UnityEngine.Vector3 c = vertices[triangles[3 * t + 2]];

                //normals[triangles[3 * t]] += UnityEngine.Vector3.Cross(b - a, c - a);
                //normals[triangles[3 * t + 1]] += UnityEngine.Vector3.Cross(c - b, a - b);
                //normals[triangles[3 * t + 2]] += UnityEngine.Vector3.Cross(a - c, b - c);
            }



            // Assign to mesh
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.normals = normals;
            mesh.uv2 = gradientVector_xz;

            // Assign mesh to MeshFilter
            GetComponent<MeshFilter>().mesh = mesh;
        }


        void OnDrawGizmos()
        {
            for (int i = 0; i < vertices.Length; i++)
            {
                Gizmos.DrawLine(vertices[i], vertices[i] + normals[i] * normalGizmoScale);
            }

            Gizmos.color = Color.red;
            for (int i = 0; i < slope.Length; i++)
            {
                Gizmos.DrawLine(vertices[i], vertices[i] + gradientVector[i] * slopeGizmoScale);
            }

            foreach (UnityEngine.Vector2 v in cellCenters)
            {
                Gizmos.DrawSphere(new UnityEngine.Vector3(v.x, 0f, v.y), voronoiGizmoScale);
            }

            foreach (UnityEngine.Vector2 v in cells)
            {
                Gizmos.color = Color.blue;
                Gizmos.DrawSphere(new UnityEngine.Vector3(v.x, 0f, v.y), voronoiGizmoScale);
            }


        }
    }

}