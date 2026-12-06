import type { GeoPoint } from '../api/types';

/** Approximate area of a boundary in km² (fine for city-sized polygons). */
export function areaKm2(boundary: GeoPoint[]): number {
  if (boundary.length < 3) return 0;
  const lat0 = (boundary.reduce((sum, p) => sum + p.latitude, 0) / boundary.length) * (Math.PI / 180);
  const kmPerDegLat = 110.574;
  const kmPerDegLng = 111.32 * Math.cos(lat0);
  let twice = 0;
  for (let i = 0; i < boundary.length; i++) {
    const a = boundary[i];
    const b = boundary[(i + 1) % boundary.length];
    twice += a.longitude * kmPerDegLng * (b.latitude * kmPerDegLat) - b.longitude * kmPerDegLng * (a.latitude * kmPerDegLat);
  }
  return Math.abs(twice) / 2;
}
