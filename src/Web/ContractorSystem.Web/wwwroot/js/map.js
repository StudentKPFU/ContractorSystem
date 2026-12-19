(function () {
    const maps = new Map();

    function setMarker(elementId, latitude, longitude) {
        const entry = maps.get(elementId);
        if (!entry) {
            return;
        }

        if (!entry.marker) {
            entry.marker = L.marker([latitude, longitude], { draggable: true }).addTo(entry.map);
            entry.marker.on('dragend', (event) => {
                const point = event.target.getLatLng();
                entry.dotNetRef.invokeMethodAsync('OnMapClicked', point.lat, point.lng);
            });
        } else {
            entry.marker.setLatLng([latitude, longitude]);
        }
    }

    function ensureMap(elementId, dotNetRef, latitude, longitude, zoom) {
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

        entry = { map: map, marker: null, dotNetRef: dotNetRef };
        map.on('click', (event) => {
            const point = event.latlng;
            setMarker(elementId, point.lat, point.lng);
            entry.dotNetRef.invokeMethodAsync('OnMapClicked', point.lat, point.lng);
        });

        maps.set(elementId, entry);
        return entry;
    }

    window.contractorMap = {
        init: function (elementId, dotNetRef, latitude, longitude) {
            const entry = ensureMap(elementId, dotNetRef, latitude, longitude, 12);
            if (entry) {
                // Карта должна пересчитать размеры после вставки в разметку.
                entry.map.invalidateSize();
            }
        },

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
