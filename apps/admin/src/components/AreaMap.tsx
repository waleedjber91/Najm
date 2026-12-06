import L from 'leaflet';
import type { ReactNode } from 'react';
import { CircleMarker, MapContainer, Marker, Polygon, TileLayer, Tooltip, useMap, useMapEvents } from 'react-leaflet';
import { useEffect, useRef } from 'react';
import type { GeoPoint, ServiceArea } from '../api/types';
import { mapDefaults } from '../config/brand';

// OpenStreetMap tiles are fine for an internal admin tool in development. For production traffic, use a tile
// provider with an agreement (OSM's tile usage policy discourages heavy use).
const tiles = {
  url: 'https://tile.openstreetmap.org/{z}/{x}/{y}.png',
  attribution: '&copy; OpenStreetMap contributors',
};

const vertexIcon = L.divIcon({
  className: '',
  html: '<div style="width:14px;height:14px;border-radius:50%;background:#fff;border:3px solid #0b72f2;box-shadow:0 0 2px #0006"></div>',
  iconSize: [14, 14],
  iconAnchor: [7, 7],
});

const toLatLng = (p: GeoPoint): [number, number] => [p.latitude, p.longitude];

function ClickHandler({ onClick }: { onClick: (point: GeoPoint) => void }) {
  useMapEvents({ click: (e) => onClick({ latitude: round(e.latlng.lat), longitude: round(e.latlng.lng) }) });
  return null;
}

/** Fits the view to the given points the first time any are known (not on every edit). */
function FitTo({ points }: { points: GeoPoint[] }) {
  const map = useMap();
  const fitted = useRef(false);
  useEffect(() => {
    if (!fitted.current && points.length > 0) {
      fitted.current = true;
      map.fitBounds(L.latLngBounds(points.map(toLatLng)).pad(0.2), { maxZoom: 15 });
    }
  }, [points, map]);
  return null;
}

const round = (value: number) => Math.round(value * 1e6) / 1e6;

export function BaseMap({ children, height = 480 }: { children?: ReactNode; height?: number | string }) {
  // Leaflet does not support RTL layout; keep the map itself LTR.
  return (
    <div
      dir="ltr"
      style={{ height, isolation: 'isolate', borderRadius: 8, overflow: 'hidden', border: '1px solid var(--app-border)' }}
    >
      <MapContainer center={mapDefaults.center} zoom={mapDefaults.zoom} style={{ height: '100%', width: '100%' }}>
        <TileLayer url={tiles.url} attribution={tiles.attribution} />
        {children}
      </MapContainer>
    </div>
  );
}

/**
 * Areas on the map: active green, inactive grey dashed. With `selectedId` that area is drawn in `selectedColor` on
 * top; with `onSelect` clicking an area selects it.
 */
export function AreaShapes({
  areas,
  label,
  selectedId,
  selectedColor = '#0b72f2',
  onSelect,
}: {
  areas: ServiceArea[];
  label: (a: ServiceArea) => string;
  selectedId?: string | null;
  selectedColor?: string;
  onSelect?: (a: ServiceArea) => void;
}) {
  // The selected area last, so it is drawn above overlapping ones.
  const ordered = [...areas].sort((a, b) => Number(a.id === selectedId) - Number(b.id === selectedId));
  return (
    <>
      {ordered.map((area) => {
        const selected = area.id === selectedId;
        return (
          <Polygon
            key={`${area.id}-${selected}`}
            positions={area.boundary.map(toLatLng)}
            pathOptions={{
              color: selected ? selectedColor : area.isActive ? '#2f9e44' : '#868e96',
              weight: selected ? 3 : 2,
              fillOpacity: selected ? 0.28 : 0.15,
              dashArray: area.isActive || selected ? undefined : '6',
            }}
            eventHandlers={onSelect ? { click: () => onSelect(area) } : undefined}
          >
            <Tooltip sticky>{label(area)}</Tooltip>
          </Polygon>
        );
      })}
    </>
  );
}

/** Moves the view to the given points whenever `focusKey` changes (e.g. the selected area). */
export function FocusOn({ points, focusKey }: { points: GeoPoint[]; focusKey: string }) {
  const map = useMap();
  useEffect(() => {
    if (points.length > 0) {
      map.flyToBounds(L.latLngBounds(points.map(toLatLng)).pad(0.15), { maxZoom: 15, duration: 0.5 });
    }
    // Only when the key changes, not on every render's new points array.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [focusKey, map]);
  return null;
}

/** Click to add a corner, drag corners to adjust. */
export function PolygonEditor({
  value,
  onChange,
  others,
  label,
}: {
  value: GeoPoint[];
  onChange: (points: GeoPoint[]) => void;
  others: ServiceArea[];
  label: (a: ServiceArea) => string;
}) {
  return (
    <BaseMap>
      <FitTo points={value.length > 0 ? value : others.flatMap((a) => a.boundary)} />
      <AreaShapes areas={others.map((a) => ({ ...a, isActive: false }))} label={label} />
      <ClickHandler onClick={(point) => onChange([...value, point])} />
      {value.length >= 2 && <Polygon positions={value.map(toLatLng)} pathOptions={{ color: '#0b72f2', weight: 3 }} />}
      {value.map((point, index) => (
        <Marker
          key={index}
          position={toLatLng(point)}
          icon={vertexIcon}
          draggable
          eventHandlers={{
            dragend: (e) => {
              const { lat, lng } = (e.target as L.Marker).getLatLng();
              onChange(value.map((p, i) => (i === index ? { latitude: round(lat), longitude: round(lng) } : p)));
            },
          }}
        />
      ))}
    </BaseMap>
  );
}

/** Pick a single location (e.g. a customer address). */
export function PointPicker({
  value,
  onChange,
  areas,
  label,
}: {
  value: GeoPoint | null;
  onChange: (point: GeoPoint) => void;
  areas: ServiceArea[];
  label: (a: ServiceArea) => string;
}) {
  return (
    <BaseMap height={420}>
      <FitTo points={areas.filter((a) => a.isActive).flatMap((a) => a.boundary)} />
      <AreaShapes areas={areas} label={label} />
      <ClickHandler onClick={onChange} />
      {value && <CircleMarker center={toLatLng(value)} radius={9} pathOptions={{ color: '#e8590c', fillOpacity: 0.9 }} />}
    </BaseMap>
  );
}

/** A read-only map centred on one point (e.g. a booking's location). */
export function PinMap({ point, height = 200 }: { point: GeoPoint; height?: number | string }) {
  return (
    <BaseMap height={height}>
      <FitTo points={[point]} />
      <CircleMarker center={toLatLng(point)} radius={9} pathOptions={{ color: '#e8590c', fillOpacity: 0.9 }} />
    </BaseMap>
  );
}
