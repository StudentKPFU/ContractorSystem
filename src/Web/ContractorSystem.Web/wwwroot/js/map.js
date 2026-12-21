(function () {
    const maps = new Map();

    function decodeBase64(value) {
        const binary = atob(value);
        const bytes = new Uint8Array(binary.length);
        for (let i = 0; i < binary.length; i++) {
            bytes[i] = binary.charCodeAt(i);
        }
        return bytes;
    }

    function wkbToGeoJson(geometryWkb) {
        if (!geometryWkb) {
            return null;
        }

        const bytes = decodeBase64(geometryWkb);
        let pos = 0;

        function readByte() {
            return bytes[pos++];
        }

        function readUInt32() {
            const value = bytes[pos] | (bytes[pos + 1] << 8) | (bytes[pos + 2] << 16) | (bytes[pos + 3] << 24);
            pos += 4;
            return value >>> 0;
        }

        function readDouble() {
            const view = new DataView(bytes.buffer, bytes.byteOffset + pos, 8);
            const value = view.getFloat64(0, true);
            pos += 8;
            return value;
        }

        function readPoint(hasZ, hasM) {
            const x = readDouble();
            const y = readDouble();
            if (hasZ) {
                readDouble();
            }
            if (hasM) {
                readDouble();
            }
            return [x, y];
        }

        function readPoints(hasZ, hasM) {
            const count = readUInt32();
            const points = [];
            for (let i = 0; i < count; i++) {
                points.push(readPoint(hasZ, hasM));
            }
            return points;
        }

        function readGeometry() {
            readByte();
            let type = readUInt32();
            const hasZ = (type & 0x80000000) !== 0;
            const hasM = (type & 0x40000000) !== 0;
            const hasSrid = (type & 0x20000000) !== 0;
            type &= 0x0FFFFFFF;
            if (hasSrid) {
                pos += 4;
            }

            if (type === 1) {
                return { type: 'Point', coordinates: readPoint(hasZ, hasM) };
            }
            if (type === 2) {
                return { type: 'LineString', coordinates: readPoints(hasZ, hasM) };
            }
            if (type === 3) {
                const rings = readUInt32();
                const coordinates = [];
                for (let i = 0; i < rings; i++) {
                    coordinates.push(readPoints(hasZ, hasM));
                }
                return { type: 'Polygon', coordinates: coordinates };
            }
            if (type === 4 || type === 5 || type === 6 || type === 7) {
                const count = readUInt32();
                const children = [];
                for (let i = 0; i < count; i++) {
                    children.push(readGeometry());
                }
                if (type === 4) {
                    return { type: 'MultiPoint', coordinates: children.map(child => child.coordinates) };
                }
                if (type === 5) {
                    return { type: 'MultiLineString', coordinates: children.map(child => child.coordinates) };
                }
                if (type === 6) {
                    return { type: 'MultiPolygon', coordinates: children.map(child => child.coordinates) };
                }
                return { type: 'GeometryCollection', geometries: children };
            }

            throw new Error('Unsupported WKB geometry type: ' + type);
        }

        try {
            return readGeometry();
        } catch (error) {
            console.warn('Не удалось разобрать геометрию объекта', error);
            return null;
        }
    }

    function colorForKind(assetKindCode) {
        if (!assetKindCode) return '#607d8b';
        if (assetKindCode.startsWith('WaterPipe') || assetKindCode === 'Well') return '#1e88e5';
        if (assetKindCode.startsWith('HeatPipe')) return '#e53935';
        if (assetKindCode.startsWith('ElectricCable') || assetKindCode === 'Lift' || assetKindCode === 'StreetLight') return '#fb8c00';
        if (assetKindCode.startsWith('Road')) return '#6d4c41';
        if (assetKindCode.startsWith('WasteContainer')) return '#43a047';
        if (assetKindCode.startsWith('Apartment')) return '#3f51b5';
        if (assetKindCode === 'Courtyard' || assetKindCode === 'Park' || assetKindCode === 'Lawn') return '#2e7d32';
        return '#607d8b';
    }

    function styleForGeometry(geometry, assetKindCode) {
        const color = colorForKind(assetKindCode);
        if (geometry.type === 'Point' || geometry.type === 'MultiPoint') {
            return { radius: 6, color: color, weight: 2, fillColor: color, fillOpacity: 0.9 };
        }
        if (geometry.type === 'Polygon' || geometry.type === 'MultiPolygon') {
            return { color: color, weight: 1, fillColor: color, fillOpacity: 0.22 };
        }
        return { color: color, weight: 2, opacity: 0.85, fillOpacity: 0 };
    }

    function pointInRing(lat, lng, ring) {
        let inside = false;
        for (let i = 0, j = ring.length - 1; i < ring.length; j = i++) {
            const yi = ring[i][1];
            const xi = ring[i][0];
            const yj = ring[j][1];
            const xj = ring[j][0];
            const intersects = ((yi > lat) !== (yj > lat))
                && (lng < (xj - xi) * (lat - yi) / (yj - yi) + xi);
            if (intersects) {
                inside = !inside;
            }
        }
        return inside;
    }

    function pointInPolygon(lat, lng, rings) {
        if (!rings || rings.length === 0 || !pointInRing(lat, lng, rings[0])) {
            return false;
        }
        for (let i = 1; i < rings.length; i++) {
            if (pointInRing(lat, lng, rings[i])) {
                return false;
            }
        }
        return true;
    }

    function segmentDistanceMeters(lat, lng, a, b) {
        const cos = Math.cos(lat * Math.PI / 180) * 111320;
        const ax = (a[0] - lng) * cos;
        const ay = (a[1] - lat) * 111320;
        const bx = (b[0] - lng) * cos;
        const by = (b[1] - lat) * 111320;
        const dx = bx - ax;
        const dy = by - ay;
        const lengthSquared = dx * dx + dy * dy;
        const t = lengthSquared === 0
            ? 0
            : Math.max(0, Math.min(1, -(ax * dx + ay * dy) / lengthSquared));
        const x = ax + t * dx;
        const y = ay + t * dy;
        return Math.sqrt(x * x + y * y);
    }

    function distanceToLine(lat, lng, coordinates) {
        let best = Infinity;
        for (let i = 0; i < coordinates.length - 1; i++) {
            best = Math.min(best, segmentDistanceMeters(lat, lng, coordinates[i], coordinates[i + 1]));
        }
        return best;
    }

    function distanceToRing(lat, lng, ring) {
        let best = Infinity;
        for (let i = 0; i < ring.length - 1; i++) {
            best = Math.min(best, segmentDistanceMeters(lat, lng, ring[i], ring[i + 1]));
        }
        return best;
    }

    function geometryRelation(geometry, lat, lng) {
        if (geometry.type === 'Point') {
            return {
                inside: false,
                distance: segmentDistanceMeters(lat, lng, geometry.coordinates, geometry.coordinates)
            };
        }
        if (geometry.type === 'LineString') {
            return { inside: false, distance: distanceToLine(lat, lng, geometry.coordinates) };
        }
        if (geometry.type === 'MultiLineString') {
            const distances = geometry.coordinates.map(line => distanceToLine(lat, lng, line));
            return { inside: false, distance: Math.min(...distances) };
        }
        if (geometry.type === 'Polygon') {
            if (pointInPolygon(lat, lng, geometry.coordinates)) {
                return { inside: true, distance: 0 };
            }
            const distances = geometry.coordinates.map(ring => distanceToRing(lat, lng, ring));
            return { inside: false, distance: Math.min(...distances) };
        }
        if (geometry.type === 'MultiPolygon') {
            let distance = Infinity;
            for (const polygon of geometry.coordinates) {
                if (pointInPolygon(lat, lng, polygon)) {
                    return { inside: true, distance: 0 };
                }
                for (const ring of polygon) {
                    distance = Math.min(distance, distanceToRing(lat, lng, ring));
                }
            }
            return { inside: false, distance: distance };
        }
        if (geometry.type === 'MultiPoint') {
            const distances = geometry.coordinates.map(point => segmentDistanceMeters(lat, lng, point, point));
            return { inside: false, distance: Math.min(...distances) };
        }
        if (geometry.type === 'GeometryCollection') {
            let inside = false;
            let distance = Infinity;
            for (const child of geometry.geometries || []) {
                const relation = geometryRelation(child, lat, lng);
                inside = inside || relation.inside;
                distance = Math.min(distance, relation.distance);
            }
            return inside ? { inside: true, distance: 0 } : { inside: false, distance: distance };
        }
        return { inside: false, distance: Infinity };
    }

    function findBestFacility(entries, lat, lng, assetKindCode) {
        let best = null;
        for (const entry of entries) {
            if (assetKindCode && entry.kind !== assetKindCode) {
                continue;
            }
            const relation = geometryRelation(entry.geometry, lat, lng);
            if (!relation.inside && relation.distance > 50) {
                continue;
            }
            const candidate = {
                id: entry.id,
                inside: relation.inside,
                distance: relation.distance,
            };
            if (!best
                || (candidate.inside && !best.inside)
                || (candidate.inside === best.inside
                    && (candidate.distance < best.distance
                        || (candidate.distance === best.distance && candidate.id < best.id)))) {
                best = candidate;
            }
        }
        return best ? best.id : null;
    }


    function collectLeafLayers(layer, output) {
        if (typeof layer.eachLayer === 'function') {
            layer.eachLayer(child => collectLeafLayers(child, output));
            return;
        }
        output.push(layer);
    }

    function highlightedStyle(baseStyle, geometry) {
        if (geometry.type === 'Point' || geometry.type === 'MultiPoint') {
            return Object.assign({}, baseStyle, { radius: 9, color: '#ffeb3b', weight: 4 });
        }
        if (geometry.type === 'Polygon' || geometry.type === 'MultiPolygon') {
            return Object.assign({}, baseStyle, {
                color: '#ffeb3b',
                weight: 4,
                fillColor: '#ffeb3b',
                fillOpacity: 0.45,
            });
        }
        return Object.assign({}, baseStyle, { color: '#ffeb3b', weight: 5 });
    }

    function updateHighlightStyles(entry) {
        for (const facility of entry.facilityEntries) {
            const highlighted = entry.highlightedId !== null && entry.highlightedId === facility.id;
            const style = highlighted
                ? highlightedStyle(facility.style, facility.geometry)
                : facility.style;
            for (const leaf of facility.leaves) {
                if (leaf.setStyle) {
                    leaf.setStyle(style);
                }
                if (leaf.setRadius && style.radius) {
                    leaf.setRadius(style.radius);
                }
                if (highlighted && leaf.bringToFront) {
                    leaf.bringToFront();
                }
            }
        }
    }

    function setFacilities(elementId, facilities) {
        const entry = maps.get(elementId);
        if (!entry) {
            return;
        }

        if (entry.facilityLayerGroup) {
            entry.facilityLayerGroup.clearLayers();
        } else {
            entry.facilityLayerGroup = L.layerGroup().addTo(entry.map);
        }
        entry.facilityEntries = [];

        for (const item of facilities || []) {
            const geometry = wkbToGeoJson(item.geometryWkb);
            if (!geometry) {
                continue;
            }
            const style = styleForGeometry(geometry, item.assetKindCode);
            const feature = {
                type: 'Feature',
                geometry: geometry,
                properties: {
                    id: item.id,
                    name: item.name,
                    assetKindCode: item.assetKindCode,
                },
            };
            const layer = L.geoJSON(feature, {
                interactive: false,
                style: () => style,
                pointToLayer: (_, latlng) => L.circleMarker(latlng, style),
            });
            const leaves = [];
            collectLeafLayers(layer, leaves);
            layer.addTo(entry.facilityLayerGroup);
            entry.facilityEntries.push({
                id: String(item.id),
                kind: item.assetKindCode,
                geometry: geometry,
                style: style,
                leaves: leaves,
            });
        }

        updateHighlightStyles(entry);
    }

    function setHighlight(elementId, facilityId) {
        const entry = maps.get(elementId);
        if (!entry) {
            return;
        }
        entry.highlightedId = facilityId ? String(facilityId) : null;
        updateHighlightStyles(entry);
    }

    function clearHighlight(elementId) {
        setHighlight(elementId, null);
    }

    function highlightForPoint(elementId, latitude, longitude, assetKindCode) {
        const entry = maps.get(elementId);
        if (!entry) {
            return;
        }
        const facilityId = findBestFacility(entry.facilityEntries, latitude, longitude, assetKindCode);
        entry.highlightedId = facilityId;
        updateHighlightStyles(entry);
    }

    function setMarker(elementId, latitude, longitude) {
        const entry = maps.get(elementId);
        if (!entry) {
            return;
        }

        if (!entry.marker) {
            entry.marker = L.marker([latitude, longitude], { draggable: entry.interactive }).addTo(entry.map);
            if (entry.interactive) {
                entry.marker.on('dragend', (event) => {
                    const point = event.target.getLatLng();
                    entry.dotNetRef.invokeMethodAsync('OnMapClicked', point.lat, point.lng);
                });
            }
        } else {
            entry.marker.setLatLng([latitude, longitude]);
        }
    }

    function ensureMap(elementId, dotNetRef, latitude, longitude, zoom, interactive) {
        const container = document.getElementById(elementId);
        if (!container) {
            return null;
        }

        let entry = maps.get(elementId);
        if (entry) {
            return entry;
        }

        const map = L.map(container, { zoomControl: true }).setView([latitude, longitude], zoom);
        L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
            maxZoom: 19,
            attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>'
        }).addTo(map);

        entry = {
            map: map,
            marker: null,
            dotNetRef: dotNetRef,
            interactive: interactive !== false,
            facilityLayerGroup: null,
            facilityEntries: [],
            highlightedId: null,
        };
        if (entry.interactive) {
            map.on('click', (event) => {
                const point = event.latlng;
                setMarker(elementId, point.lat, point.lng);
                entry.dotNetRef.invokeMethodAsync('OnMapClicked', point.lat, point.lng);
            });
        }

        maps.set(elementId, entry);
        return entry;
    }

    window.contractorMap = {
        init: function (elementId, dotNetRef, latitude, longitude, zoom, interactive) {
            const entry = ensureMap(elementId, dotNetRef, latitude, longitude, zoom || 15, interactive);
            if (entry) {
                // Карта должна пересчитать размеры после вставки в разметку.
                entry.map.invalidateSize();
            }
        },

        setFacilities: setFacilities,

        setHighlight: setHighlight,

        clearHighlight: clearHighlight,

        highlightForPoint: highlightForPoint,

        setMarker: function (elementId, latitude, longitude) {
            setMarker(elementId, latitude, longitude);
        },

        clearMarker: function (elementId) {
            const entry = maps.get(elementId);
            if (entry && entry.marker) {
                entry.map.removeLayer(entry.marker);
                entry.marker = null;
            }
        },

        tryLocate: function (elementId) {
            const entry = maps.get(elementId);
            if (!entry) {
                return;
            }

            if (!navigator.geolocation) {
                entry.dotNetRef.invokeMethodAsync('OnLocationError', 'Браузер не поддерживает геолокацию.');
                return;
            }

            navigator.geolocation.getCurrentPosition(
                (position) => {
                    const latitude = position.coords.latitude;
                    const longitude = position.coords.longitude;
                    entry.map.setView([latitude, longitude], 16);
                    setMarker(elementId, latitude, longitude);
                    entry.dotNetRef.invokeMethodAsync('OnLocationFound', latitude, longitude);
                },
                (error) => entry.dotNetRef.invokeMethodAsync(
                    'OnLocationError',
                    'Не удалось определить местоположение: ' + error.message),
                { enableHighAccuracy: true, timeout: 10000 });
        },

        dispose: function (elementId) {
            const entry = maps.get(elementId);
            if (!entry) {
                return;
            }

            entry.map.remove();
            maps.delete(elementId);
        }
    };
})();
