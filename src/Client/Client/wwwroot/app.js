// Локальная консоль ручного теста. Пароли тестовых аккаунтов заданы здесь
// намеренно: это dev-only инструмент, а не production-клиент.
const accounts = [
    { label: "Resident", username: "resident-01", password: "Resident!2026" },
    { label: "ALD · Dispatcher", username: "ald-dispatcher-01", password: "Contractor!2026" },
    { label: "ALD · Worker", username: "ald-worker-01", password: "Contractor!2026" },
    { label: "ALD · Foreman", username: "ald-foreman-01", password: "Contractor!2026" },
    { label: "Water · Dispatcher", username: "water-dispatcher-01", password: "Contractor!2026" },
    { label: "Water · Worker", username: "water-worker-01", password: "Contractor!2026" },
    { label: "CityAdmin", username: "city-admin-01", password: "Contractor!2026" },
];

const api = {
    incident: "/api/incident/api/v1",
    dispatch: "/api/dispatch/api/v1",
    files: "/api/files/api/v1",
    nsi: "/api/nsi/api/v1",
};

const state = {
    upload: null,
    attachmentId: null,
};

const $ = (id) => document.getElementById(id);

function uuid() {
    if (crypto.randomUUID) {
        return crypto.randomUUID();
    }

    return "xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx".replace(/[xy]/g, (char) => {
        const random = Math.random() * 16 | 0;
        const value = char === "x" ? random : (random & 0x3 | 0x8);
        return value.toString(16);
    });
}

function showResponse(response, data, text) {
    const correlationId = response.headers.get("X-Correlation-Id");
    const body = data !== undefined
        ? (typeof data === "string" ? data : JSON.stringify(data, null, 2))
        : text;

    $("output").textContent =
        `HTTP ${response.status} ${response.statusText}\n` +
        (correlationId ? `X-Correlation-Id: ${correlationId}\n` : "") +
        `\n${body || "(пустое тело)"}`;
}

async function request(method, url, body, extraHeaders = {}) {
    const headers = {
        "X-Correlation-Id": uuid(),
        ...extraHeaders,
    };

    const options = {
        method,
        headers,
        credentials: "same-origin",
    };

    if (body !== undefined) {
        headers["Content-Type"] = "application/json";
        options.body = JSON.stringify(body);
    }

    const response = await fetch(url, options);
    const text = await response.text();
    let data;

    try {
        data = text ? JSON.parse(text) : undefined;
    } catch {
        data = text;
    }

    showResponse(response, data, text);
    return { response, data, text };
}

async function login(account) {
    try {
        const result = await request(
            "POST",
            "/manual-auth/login",
            { username: account.username, password: account.password });

        if (result.response.ok) {
            await loadMe();
        }
    } catch (error) {
        $("output").textContent = `Ошибка входа: ${error}`;
    }
}

async function logout() {
    try {
        await fetch("/manual-auth/logout", {
            method: "POST",
            credentials: "same-origin",
        });
        await loadMe();
    } catch (error) {
        $("output").textContent = `Ошибка выхода: ${error}`;
    }
}

function renderAccounts(activeUsername) {
    const container = $("accounts");
    container.replaceChildren();

    for (const account of accounts) {
        const button = document.createElement("button");
        button.type = "button";
        button.textContent = account.label + (activeUsername === account.username ? " ✓" : "");
        button.title = account.username;
        button.addEventListener("click", () => login(account));
        container.appendChild(button);
        container.appendChild(document.createTextNode(" "));
    }
}

async function loadMe() {
    try {
        const response = await fetch("/manual-auth/me", {
            credentials: "same-origin",
        });

        if (!response.ok) {
            $("current-user").textContent = "не выполнен вход";
            renderAccounts();
            return;
        }

        const me = await response.json();
        $("current-user").textContent = JSON.stringify(me, null, 2);
        renderAccounts(me.user);
    } catch (error) {
        $("current-user").textContent = `Ошибка: ${error}`;
    }
}

function setReportPreset(assetKind, latitude, longitude, address) {
    $("report-category").value = "WATER";
    $("report-asset-kind").value = assetKind;
    $("report-lat").value = latitude;
    $("report-lon").value = longitude;
    $("report-address").value = address;
}

async function createReport() {
    const attachmentIds = $("report-attachments").value
        .split(",")
        .map((value) => value.trim())
        .filter(Boolean);

    const body = {
        categoryCode: $("report-category").value.trim(),
        description: $("report-description").value.trim(),
        addressText: $("report-address").value.trim() || null,
        latitude: Number($("report-lat").value),
        longitude: Number($("report-lon").value),
        assetKindCode: $("report-asset-kind").value.trim() || null,
        attachmentIds,
    };

    await request(
        "POST",
        `${api.incident}/reports`,
        body,
        { "Idempotency-Key": $("report-idempotency").value });
}

function setFileInfo() {
    const file = $("upload-file").files[0];
    if (!file) {
        $("upload-size").value = "";
        return;
    }

    $("upload-size").value = String(file.size);
    if ($("upload-content-type").value.trim() === "" && file.type) {
        $("upload-content-type").value = file.type;
    }
}

async function createUpload() {
    const file = $("upload-file").files[0];
    if (!file) {
        $("output").textContent = "Сначала выберите файл.";
        return;
    }

    const body = {
        kind: $("upload-kind").value,
        contentType: $("upload-content-type").value.trim() || file.type || "application/octet-stream",
        sizeBytes: file.size,
    };

    const result = await request("POST", `${api.files}/uploads`, body);
    if (result.response.ok) {
        state.upload = result.data;
        state.attachmentId = null;
        $("attachment-id").value = "";
        $("upload-state").textContent = JSON.stringify(result.data, null, 2);
    }
}

async function sendToMinio() {
    const file = $("upload-file").files[0];
    if (!file || !state.upload) {
        $("output").textContent = "Нужны файл и созданная upload-сессия.";
        return;
    }

    const form = new FormData();
    for (const [name, value] of Object.entries(state.upload.upload.fields)) {
        form.append(name, value);
    }

    // Поле file должно быть последним: на нём заканчивается multipart-форма MinIO.
    form.append("file", file);

    try {
        const response = await fetch(state.upload.upload.url, {
            method: "POST",
            body: form,
        });
        const text = await response.text();
        $("output").textContent =
            `HTTP ${response.status} ${response.statusText} (MinIO)\n\n${text || "(пустое тело)"}`;
    } catch (error) {
        $("output").textContent = `Ошибка загрузки в MinIO: ${error}`;
    }
}

async function confirmUpload() {
    if (!state.upload) {
        $("output").textContent = "Сначала создайте upload-сессию.";
        return;
    }

    const result = await request(
        "POST",
        `${api.files}/uploads/${state.upload.uploadSessionId}/confirm`);

    if (result.response.ok) {
        state.attachmentId = result.data.attachmentId;
        $("attachment-id").value = state.attachmentId;
        $("attachment-link").href = "#";
    }
}

async function getAttachmentUrl() {
    const attachmentId = $("attachment-id").value.trim();
    if (!attachmentId) {
        $("output").textContent = "Нет attachmentId.";
        return;
    }

    const result = await request(
        "GET",
        `${api.files}/attachments/${encodeURIComponent(attachmentId)}/url`);

    if (result.response.ok && result.data?.url) {
        $("attachment-link").href = result.data.url;
    }
}

function useAttachment() {
    const attachmentId = $("attachment-id").value.trim();
    if (!attachmentId) {
        $("output").textContent = "Нет attachmentId.";
        return;
    }

    const current = $("report-attachments").value.trim();
    $("report-attachments").value = current ? `${current}, ${attachmentId}` : attachmentId;
}

async function getWorkOrder() {
    const workOrderId = $("work-order-id").value.trim();
    if (!workOrderId) {
        $("output").textContent = "Укажите WorkOrderId (например, из Kafka UI).";
        return;
    }

    await request(
        "GET",
        `${api.dispatch}/work-orders/${encodeURIComponent(workOrderId)}`);
}

async function acceptWorkOrder() {
    const workOrderId = $("work-order-id").value.trim();
    if (!workOrderId) {
        $("output").textContent = "Укажите WorkOrderId.";
        return;
    }

    await request(
        "POST",
        `${api.dispatch}/work-orders/${encodeURIComponent(workOrderId)}/accept`);
}

async function rejectWorkOrder() {
    const workOrderId = $("work-order-id").value.trim();
    if (!workOrderId) {
        $("output").textContent = "Укажите WorkOrderId.";
        return;
    }

    await request(
        "POST",
        `${api.dispatch}/work-orders/${encodeURIComponent(workOrderId)}/reject`,
        { reason: $("reject-reason").value });
}

async function getSnapshot() {
    const scope = $("nsi-scope").value;
    const version = $("nsi-version").value.trim();
    const query = version ? `?version=${encodeURIComponent(version)}` : "";

    await request(
        "GET",
        `${api.nsi}/catalog/${encodeURIComponent(scope)}/snapshot${query}`);
}

async function publishCatalog() {
    const scope = $("nsi-scope").value;

    await request(
        "POST",
        `${api.nsi}/catalog/${encodeURIComponent(scope)}/publish`);
}

async function checkHealth() {
    try {
        const response = await fetch("/health", { credentials: "same-origin" });
        const text = await response.text();
        showResponse(response, text, text);
    } catch (error) {
        $("output").textContent = `Ошибка healthcheck: ${error}`;
    }
}

function newIdempotencyKey() {
    $("report-idempotency").value = uuid();
}

$("refresh-account").addEventListener("click", loadMe);
$("logout").addEventListener("click", logout);
$("new-idempotency").addEventListener("click", newIdempotencyKey);
$("preset-ald").addEventListener("click", () =>
    setReportPreset("ApartmentBuilding", "55.74386", "49.18141", "г. Казань, Деревня Универсиады, 2"));
$("preset-water").addEventListener("click", () =>
    setReportPreset("WaterPipe", "55.74200", "49.18250", "г. Казань, Деревня Универсиады"));
$("create-report").addEventListener("click", createReport);
$("upload-file").addEventListener("change", setFileInfo);
$("create-upload").addEventListener("click", createUpload);
$("send-to-minio").addEventListener("click", sendToMinio);
$("confirm-upload").addEventListener("click", confirmUpload);
$("get-attachment-url").addEventListener("click", getAttachmentUrl);
$("use-attachment").addEventListener("click", useAttachment);
$("get-work-order").addEventListener("click", getWorkOrder);
$("accept-work-order").addEventListener("click", acceptWorkOrder);
$("reject-work-order").addEventListener("click", rejectWorkOrder);
$("get-snapshot").addEventListener("click", getSnapshot);
$("publish-catalog").addEventListener("click", publishCatalog);
$("check-health").addEventListener("click", checkHealth);

newIdempotencyKey();
renderAccounts();
loadMe();
