using Lemons.Core.City;
using UnityEngine;

namespace Lemons.Game.City
{
    /// <summary>
    /// Recorre la rejilla de calles de tesela en tesela, por su carril (coches por la calzada, peatones por la
    /// acera), girando al azar en los cruces y sin salir de los barrios abiertos. Lo usan el tráfico y los peatones.
    /// </summary>
    public sealed class StreetWalker
    {
        private readonly CityView city;
        private System.Random rng;
        public int X, Y, Dx, Dy;
        /// <summary>Progreso hacia la tesela siguiente, 0-1.</summary>
        public float T;
        /// <summary>Distancia al eje de la calle, a la derecha de la marcha (negativo = izquierda).</summary>
        public float Lane;

        public StreetWalker(CityView city, int seed)
        {
            this.city = city;
            rng = new System.Random(seed);
        }

        public bool RoadOpen(int x, int y)
        {
            var c = city.City;
            if (!CityModel.InBounds(c, x, y) || CityModel.Tile(c, x, y) != TileKind.Road) return false;
            var d = c.DistrictByIndex(CityModel.DistrictIndex(c, x, y));
            return d != null && city.DistrictIsOpen(d.Id);
        }

        /// <summary>Coloca al caminante en una tesela de calle mirando hacia una vecina abierta.</summary>
        public bool Place(int x, int y)
        {
            if (!RoadOpen(x, y)) return false;
            X = x; Y = y; T = (float)rng.NextDouble();
            for (int k = 0; k < 4; k++)
            {
                var (dx, dy) = Dir(rng.Next(4));
                if (RoadOpen(x + dx, y + dy)) { Dx = dx; Dy = dy; return true; }
            }
            return false;
        }

        private static (int, int) Dir(int i) => i switch { 0 => (1, 0), 1 => (-1, 0), 2 => (0, 1), _ => (0, -1) };

        /// <summary>Avanza <paramref name="meters"/>; al llegar a una tesela elige la siguiente.</summary>
        public void Advance(float meters)
        {
            float tile = (float)city.City.TileSize;
            T += meters / tile;
            int guard = 0;
            while (T >= 1f && guard++ < 4)
            {
                T -= 1f;
                X += Dx; Y += Dy;
                ChooseNext();
            }
        }

        private void ChooseNext()
        {
            // Opciones: seguir, girar a un lado o al otro; media vuelta solo si no hay otra.
            var options = new (int, int)[3];
            int n = 0;
            foreach (var (dx, dy) in new[] { (Dx, Dy), (Dy, -Dx), (-Dy, Dx) })
                if (RoadOpen(X + dx, Y + dy)) options[n++] = (dx, dy);
            if (n == 0) { Dx = -Dx; Dy = -Dy; return; }
            // Preferencia suave por seguir recto.
            int pick = options[0] == (Dx, Dy) && rng.NextDouble() < 0.55 ? 0 : rng.Next(n);
            (Dx, Dy) = options[pick];
        }

        /// <summary>Posición en el mundo (y = 0) y dirección de marcha.</summary>
        public Vector3 Position(out Vector3 forward)
        {
            var a = city.TileToWorld(X, Y);
            var b = city.TileToWorld(X + Dx, Y + Dy);
            forward = (b - a).normalized;
            var right = new Vector3(forward.z, 0, -forward.x);
            return Vector3.Lerp(a, b, T) + right * Lane;
        }
    }
}
