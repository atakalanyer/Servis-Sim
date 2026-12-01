using ServisMap.City;
using UnityEngine;

namespace ServisMap.Levels
{
    /// <summary>
    /// LevelData'yı harita ölçeğine göre büyütür / küçültür (konumlar, rota, engel genişlikleri, rota uzunluğu ve süreler).
    /// Idempotent: LevelData.mapScale mevcut ölçeği tutar, yalnızca hedef/mevcut oranı uygulanır.
    /// </summary>
    public static class LevelScaler
    {
        /// <summary>Uygulandıysa true döner.</summary>
        public static bool Apply(LevelData d, float target)
        {
            if (d == null) return false;
            float cur = d.mapScale <= 0f ? 1f : d.mapScale;
            float r = target / cur;
            if (Mathf.Abs(r - 1f) < 1e-5f) return false;

            d.start.position *= r;
            d.destination.position *= r;
            for (int i = 0; i < d.stops.Count; i++)
            {
                var s = d.stops[i];
                s.position *= r;
                d.stops[i] = s;
            }
            for (int i = 0; i < d.routePath.Count; i++) d.routePath[i] *= r;
            for (int i = 0; i < d.obstacles.Count; i++)
            {
                var o = d.obstacles[i];
                o.position *= r;
                if (o.type != ObstacleType.Pothole) o.size.x *= r;      // çukur araç boyutunda kalır; diğerleri yol genişliğiyle büyür
                d.obstacles[i] = o;
            }

            float dwell = 0f;
            for (int i = 0; i < d.stops.Count; i++) dwell += d.stops[i].dwellSeconds;
            d.routeLengthMeters *= r;
            d.idealDriveSeconds *= r;
            d.timeLimitSeconds = Mathf.Ceil((d.idealDriveSeconds * d.timeSlackFactor + dwell) / 5f) * 5f;
            d.mapScale = target;
            return true;
        }
    }
}
