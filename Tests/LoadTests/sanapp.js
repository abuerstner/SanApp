import http from 'k6/http';
import { Rate, Trend } from 'k6/metrics';
import { randomBytes } from 'k6/crypto';
import { sleep } from 'k6';

const baseUrl = (__ENV.BASE_URL || '').replace(/\/$/, '');
const warmupDurationMs = 15_000;
const runStartedAt = Date.now();
const successfulApiRequestDuration = new Trend('successful_api_request_duration', true);
const requestErrorRate = new Rate('request_error_rate');

export const options = {
    scenarios: {
        authenticated_users: {
            executor: 'constant-vus',
            vus: 50,
            duration: '5m',
        },
    },
    thresholds: {
        successful_api_request_duration: ['p(95)<=1000'],
        request_error_rate: ['rate<0.01'],
    },
};

export function setup() {
    if (!/^https:\/\//i.test(baseUrl)) {
        throw new Error('Set BASE_URL to the trusted HTTPS application URL.');
    }

    for (let vu = 1; vu <= 50; vu++) {
        if (!__ENV[`SANAPP_COOKIE_${vu}`]) {
            throw new Error(`Missing pre-authenticated session SANAPP_COOKIE_${vu}.`);
        }
    }
}

export default function () {
    const jar = http.cookieJar();
    jar.set(baseUrl, 'SanApp.Identity', __ENV[`SANAPP_COOKIE_${__VU}`], {
        path: '/',
        secure: true,
        httpOnly: true,
    });

    const headers = { Accept: 'application/json' };
    const overview = http.get(`${baseUrl}/api/veranstaltungen`, {
        headers,
        tags: { name: 'GET /api/veranstaltungen' },
    });
    const overviewValid = isJsonArray(overview);
    record(overview, overviewValid);
    if (!overviewValid) {
        sleep(1);
        return;
    }

    const antiforgery = http.get(`${baseUrl}/api/antiforgery`, {
        headers,
        tags: { name: 'GET /api/antiforgery' },
    });
    let requestToken;
    try {
        requestToken = antiforgery.status === 200 ? antiforgery.json('requestToken') : null;
    } catch {
        requestToken = null;
    }
    const tokenValid = typeof requestToken === 'string' && requestToken.length > 0;
    record(antiforgery, tokenValid);
    if (!tokenValid) {
        sleep(1);
        return;
    }

    const operationId = uuidV4();
    const eventPayload = JSON.stringify({
        vorgangskennung: operationId,
        name: `k6-${__VU}-${__ITER}-${operationId}`,
        startzeitpunkt: '2031-02-01T10:00:00+01:00',
        endzeitpunkt: '2031-02-01T12:00:00+01:00',
        ort: 'Berlin',
        auftraggeber: 'k6 acceptance test',
        status: 'In Planung',
    });
    const createResponse = http.post(`${baseUrl}/api/veranstaltungen`, eventPayload, {
        headers: {
            ...headers,
            'Content-Type': 'application/json',
            'X-CSRF-TOKEN': requestToken,
        },
        tags: { name: 'POST /api/veranstaltungen' },
    });

    let createdEvent;
    try {
        const body = createResponse.status === 201 ? createResponse.json() : null;
        createdEvent = body?.vorgang?.zustand === 'erfolgreich'
            ? body?.veranstaltung
            : null;
    } catch {
        createdEvent = null;
    }
    const createValid = createResponse.status === 201
        && typeof createdEvent?.id === 'string'
        && typeof createdEvent?.version === 'string';
    record(createResponse, createValid);
    if (!createValid) {
        sleep(1);
        return;
    }

    const deleteResponse = http.del(
        `${baseUrl}/api/veranstaltungen/${encodeURIComponent(createdEvent.id)}?version=${encodeURIComponent(createdEvent.version)}`,
        null,
        {
            headers: {
                ...headers,
                'X-CSRF-TOKEN': requestToken,
            },
            tags: { name: 'DELETE /api/veranstaltungen/{id}' },
        },
    );
    record(deleteResponse, deleteResponse.status === 204);
    sleep(1);
}

function record(response, expectedSuccess) {
    if (Date.now() - runStartedAt < warmupDurationMs) {
        return;
    }

    requestErrorRate.add(!expectedSuccess);
    if (expectedSuccess) {
        successfulApiRequestDuration.add(response.timings.duration);
    }
}

function isJsonArray(response) {
    if (response.status !== 200) {
        return false;
    }

    try {
        return Array.isArray(response.json());
    } catch {
        return false;
    }
}

function uuidV4() {
    const bytes = randomBytes(16);
    bytes[6] = (bytes[6] & 0x0f) | 0x40;
    bytes[8] = (bytes[8] & 0x3f) | 0x80;
    const hex = Array.from(bytes, value => value.toString(16).padStart(2, '0')).join('');

    return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}
