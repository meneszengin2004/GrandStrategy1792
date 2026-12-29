namespace GrandStrategy.GodotBridge;

/// <summary>ids.png piksel ızgarasından eyalet yüzölçümü, komşuluk ve kıyı bilgisi.</summary>
public sealed class ProvinceGeo
{
    public required int Pid { get; init; }
    public required int AreaKm2 { get; init; }
    public required int CentroidX { get; init; }
    public required int CentroidY { get; init; }
    public required float Latitude { get; init; }
    public required float Longitude { get; init; }
    public required bool Coastal { get; init; }
    public required int[] Neighbors { get; init; }
}

public static class MapTopology
{
    // ids.png'nin Miller dikey sınırları (tools/*.py ile aynı).
    private const double MyTop = 1.754944, MyBot = -1.095569;
    private const double EarthRadiusKm = 6371.0;

    private static double LatitudeAt(double row, int height)
    {
        double yw = row / height * 5280.0 - 280.0;
        double my = MyTop + yw / 5000.0 * (MyBot - MyTop);
        return 2.5 * (System.Math.Atan(System.Math.Exp(0.8 * my)) - System.Math.PI / 4.0);
    }

    /// <summary>pid 0 = deniz, 1 = sahipsiz kara. Harita yatayda sarmalanır.</summary>
    public static SortedDictionary<int, ProvinceGeo> Build(ushort[] grid, int width, int height)
    {
        if (grid.Length != width * height)
            throw new ArgumentException("Izgara boyutu genişlik × yükseklik ile uyuşmuyor.");

        int max = 0;
        foreach (ushort v in grid)
            if (v > max) max = v;
        int n = max + 1;

        var count = new long[n];
        var area = new double[n];
        var sumY = new double[n];
        var sumCos = new double[n];
        var sumSin = new double[n];
        var coastal = new bool[n];
        var edges = new HashSet<long>();

        var cos = new double[width];
        var sin = new double[width];
        for (int x = 0; x < width; x++)
        {
            double lon = (x + 0.5) / width * 2.0 * System.Math.PI - System.Math.PI;
            cos[x] = System.Math.Cos(lon);
            sin[x] = System.Math.Sin(lon);
        }

        double dLon = 2.0 * System.Math.PI / width;

        void Touch(int a, int b)
        {
            if (a == b) return;
            if (a >= 2)
            {
                if (b == 0) coastal[a] = true;
                else if (b >= 2) edges.Add(a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a);
            }
            else if (a == 0 && b >= 2)
            {
                coastal[b] = true;
            }
        }

        for (int y = 0; y < height; y++)
        {
            double pixelArea = EarthRadiusKm * EarthRadiusKm * dLon *
                System.Math.Abs(System.Math.Sin(LatitudeAt(y, height)) - System.Math.Sin(LatitudeAt(y + 1, height)));
            int row = y * width;
            for (int x = 0; x < width; x++)
            {
                int pid = grid[row + x];
                Touch(pid, grid[row + (x + 1 == width ? 0 : x + 1)]);
                if (y + 1 < height) Touch(pid, grid[row + width + x]);
                if (pid < 2) continue;
                count[pid]++;
                area[pid] += pixelArea;
                sumY[pid] += y;
                sumCos[pid] += cos[x];
                sumSin[pid] += sin[x];
            }
        }

        var neighbors = new List<int>[n];
        foreach (long edge in edges)
        {
            int a = (int)(edge >> 32), b = (int)(edge & 0xFFFFFFFF);
            (neighbors[a] ??= new List<int>()).Add(b);
            (neighbors[b] ??= new List<int>()).Add(a);
        }

        var result = new SortedDictionary<int, ProvinceGeo>();
        for (int pid = 2; pid < n; pid++)
        {
            if (count[pid] == 0) continue;
            double lon = System.Math.Atan2(sumSin[pid], sumCos[pid]);
            double cy = sumY[pid] / count[pid];
            var list = neighbors[pid];
            list?.Sort();
            result[pid] = new ProvinceGeo
            {
                Pid = pid,
                AreaKm2 = (int)System.Math.Max(1, area[pid]),
                CentroidX = System.Math.Clamp((int)((lon + System.Math.PI) / (2.0 * System.Math.PI) * width), 0, width - 1),
                CentroidY = (int)cy,
                Latitude = (float)(LatitudeAt(cy + 0.5, height) * 180.0 / System.Math.PI),
                Longitude = (float)(lon * 180.0 / System.Math.PI),
                Coastal = coastal[pid],
                Neighbors = list?.ToArray() ?? Array.Empty<int>()
            };
        }
        return result;
    }
}
