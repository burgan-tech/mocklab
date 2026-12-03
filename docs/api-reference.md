# API Reference

## Admin Endpoints

### Mock Management (`/_admin/mocks`)

| Method | Endpoint | Description |
|---|---|---|
| `GET` | `/_admin/mocks` | List all mocks |
| `GET` | `/_admin/mocks?isActive=true` | List active mocks only |
| `GET` | `/_admin/mocks?collectionId=1` | List mocks by collection |
| `GET` | `/_admin/mocks/{id}` | Get a specific mock with all its responses |
| `POST` | `/_admin/mocks` | Create a new mock |
| `PUT` | `/_admin/mocks/{id}` | Update a mock |
| `DELETE` | `/_admin/mocks/{id}` | Delete a mock |
| `PATCH` | `/_admin/mocks/{id}/toggle` | Toggle active/inactive |
| `DELETE` | `/_admin/mocks/clear` | Delete all mocks |
| `POST` | `/_admin/mocks/import/curl` | Import from cURL command |
| `POST` | `/_admin/mocks/import/openapi` | Import from OpenAPI spec |
| `POST` | `/_admin/mocks/{id}/sequence/reset` | Reset sequence counter for a mock |
| `POST` | `/_admin/mocks/sequence/reset-all` | Reset all sequence counters |

### Collection Management (`/_admin/collections`)

| Method | Endpoint | Description |
|---|---|---|
| `GET` | `/_admin/collections` | List all collections with mock counts |
| `GET` | `/_admin/collections/{id}` | Get a collection with its mocks |
| `POST` | `/_admin/collections` | Create a new collection |
| `PUT` | `/_admin/collections/{id}` | Update a collection |
| `DELETE` | `/_admin/collections/{id}` | Delete a collection (mocks keep, CollectionId set to null) |
| `POST` | `/_admin/collections/{id}/export` | Export collection as JSON |
| `POST` | `/_admin/collections/import` | Import collection from JSON |

### Data Buckets (`/_admin/collections/{collectionId}/data-buckets`)

Data buckets are named JSON datasets attached to a collection, for use in Scriban templates (e.g. `{{ persons[0].name }}`, `{{ random_item("persons") }}`).

| Method | Endpoint | Description |
|---|---|---|
| `GET` | `/_admin/collections/{id}/data-buckets` | List data buckets for the collection |
| `GET` | `/_admin/collections/{id}/data-buckets/{bucketId}` | Get one bucket (includes `data` JSON) |
| `POST` | `/_admin/collections/{id}/data-buckets` | Create a bucket (body: `name`, `description?`, `data?` JSON string) |
| `PUT` | `/_admin/collections/{id}/data-buckets/{bucketId}` | Update a bucket |
| `DELETE` | `/_admin/collections/{id}/data-buckets/{bucketId}` | Delete a bucket |

### Request Log Management (`/_admin/logs`)

| Method | Endpoint | Description |
|---|---|---|
| `GET` | `/_admin/logs` | List request logs (paginated) |
| `GET` | `/_admin/logs?method=POST&isMatched=false` | Filter logs |
| `GET` | `/_admin/logs/{id}` | Get a specific log entry |
| `GET` | `/_admin/logs/count?minutes=5` | Count recent logs |
| `DELETE` | `/_admin/logs/clear` | Clear all logs |

**Log query parameters:**

| Param | Type | Description |
|---|---|---|
| `method` | string | Filter by HTTP method (GET, POST, etc.) |
| `statusCode` | int | Filter by response status code |
| `isMatched` | bool | Filter matched/unmatched requests |
| `from` | datetime | Start date filter |
| `to` | datetime | End date filter |
| `page` | int | Page number (default: 1) |
| `pageSize` | int | Items per page (default: 50) |

---

## Mock Response Model

A mock describes **which requests it matches** and owns a list of **responses**. Every response — the default,
each conditional response and each sequence step — has the same shape: status code, body, content type, optional
delay and headers.

```json
{
  "id": 1,
  "httpMethod": "GET",
  "route": "/api/users/{id}",
  "queryString": null,
  "requestBody": null,
  "description": "User detail",
  "collectionId": null,
  "folderId": null,
  "isSequential": false,
  "isActive": true,
  "createdAt": "2026-01-30T10:00:00Z",
  "updatedAt": null,
  "responses": [
    {
      "kind": "Default",
      "order": 0,
      "statusCode": 200,
      "responseBody": "{\"id\": {{ request.route.id }}, \"name\": \"John\"}",
      "contentType": "application/json",
      "delayMs": null,
      "headers": [ { "key": "Cache-Control", "value": "no-store" } ]
    },
    {
      "kind": "Conditional",
      "order": 0,
      "conditionField": "route.id",
      "conditionOperator": "equals",
      "conditionValue": "0",
      "statusCode": 404,
      "responseBody": "{\"error\": \"User not found\"}",
      "contentType": "application/json",
      "delayMs": null,
      "headers": []
    }
  ]
}
```

**Mock fields**

| Field | Type | Required | Description |
|---|---|---|---|
| `httpMethod` | `string` | Yes | HTTP method: `GET`, `POST`, `PUT`, `DELETE`, `PATCH`, `HEAD`, `OPTIONS` |
| `route` | `string` | Yes | Route pattern to match (e.g. `/api/users`, `/api/users/{id}`) |
| `queryString` | `string` | No | Query string filter (e.g. `?category=electronics`) |
| `requestBody` | `string` | No | Fragment that must be contained in the incoming body |
| `description` | `string` | No | Human-readable description |
| `collectionId` | `int?` | No | Parent collection ID |
| `folderId` | `int?` | No | Folder inside the collection (requires `collectionId`) |
| `isSequential` | `bool` | No | Serve `Step` responses in order instead of evaluating conditionals |
| `isActive` | `bool` | Yes | Whether the mock is active |
| `responses` | `array` | Yes | Exactly one `Default`, any number of `Conditional` and `Step` responses |

**Response fields** (`responses[]`)

| Field | Type | Description |
|---|---|---|
| `kind` | `"Default" \| "Conditional" \| "Step"` | Role of the response (see [Responses](#responses)) |
| `order` | `int` | Priority for conditionals (lower first) and position for steps (0-based); ignored for the default |
| `conditionField` | `string` | Conditional only. What to inspect: `header.X`, `query.page`, `body.amount`, `route.id`, `cookie.name`, `method`, `path` |
| `conditionOperator` | `string` | Conditional only. `equals`, `notEquals`, `contains`, `startsWith`, `endsWith`, `regex`, `exists`, `notExists`, `greaterThan`, `lessThan` |
| `conditionValue` | `string` | Conditional only. Value to compare against (unused by `exists` / `notExists`) |
| `statusCode` | `int` | HTTP status code |
| `responseBody` | `string` | Body; processed as a Scriban template |
| `contentType` | `string` | Content-Type header |
| `delayMs` | `int?` | Delay before responding, in milliseconds |
| `headers` | `array` | `[{ "key", "value" }]`; values are processed as Scriban templates |

Validation on create/update:

- exactly one response with `kind: "Default"` is required;
- a `Conditional` response must have a non-empty `conditionField` (use the default response for the "else" case);
- the same condition (field + operator + value) can appear only once per mock;
- the same method + route can exist only once per collection.

---

## Collections

Collections group related mocks for organization. Each collection has a name, description, and color for visual identification in the UI.

### Create a Collection

```http
POST /_admin/collections
Content-Type: application/json

{
  "name": "Payment APIs",
  "description": "All payment-related endpoints",
  "color": "#6366f1"
}
```

### Import a Collection

Import a collection with its folders and mocks in a single request. The body is the export document
(`formatVersion: 2`):

```http
POST /_admin/collections/import
Content-Type: application/json

{
  "formatVersion": 2,
  "collection": { "name": "User APIs", "description": "User management endpoints", "color": "#22c55e" },
  "folders": [ { "name": "Profile", "color": null, "parentFolderIndex": -1 } ],
  "mocks": [
    {
      "httpMethod": "GET",
      "route": "/api/users/profile",
      "description": "User profile",
      "isActive": true,
      "folderIndex": 0,
      "responses": [
        { "kind": "Default", "statusCode": 200, "responseBody": "{\"id\": 1, \"name\": \"Mehmet\"}", "contentType": "application/json" }
      ]
    }
  ]
}
```

Folders reference their parent by index into `folders` (`-1` = root); mocks reference their folder with
`folderIndex`. Mocks with the same method + route inside one document are imported once.

**Legacy documents (format 1)** are still accepted: a mock with `statusCode` / `responseBody` / `delayMs` on the
mock itself plus `rules[]` (with `priority` and `responseHeaders`) and `sequenceItems[]` is converted on import.
A legacy rule without `conditionField` (the old "catch-all" rule) becomes the default response; rules with a
higher priority number than that catch-all were unreachable and are dropped. Rules inherit the mock-level `delayMs`.

The same importer runs for the `Mocklab:SeedDirectory` JSON files at startup (skipping collections whose name
already exists) and for `Mocklab:SeedSampleData`.

### Export a Collection

```http
POST /_admin/collections/3/export
```

Returns the collection, its folders and mocks (with all responses) in the import format above.

---

## Responses

Each mock has one **default** response and may have **conditional** responses and **sequence steps**. All three
kinds carry their own status, body, content type, headers and delay. Resolution for a matched mock:

```
isSequential?  yes -> next Step in `order` (wraps around); no steps -> Default
               no  -> first Conditional (by `order`) whose condition matches; none -> Default
```

### Conditional Responses

A conditional response is returned when its condition matches the incoming request. Conditionals are evaluated
in `order` (ascending) and the **first match wins**; when none matches the default response is returned, so the
default is the `else` branch.

> Conditionals are skipped when `isSequential` is true.

```json
{
  "kind": "Conditional",
  "order": 0,
  "conditionField": "header.Authorization",
  "conditionOperator": "notExists",
  "conditionValue": null,
  "statusCode": 401,
  "responseBody": "{\"error\": \"Token required\"}",
  "contentType": "application/json",
  "headers": [ { "key": "WWW-Authenticate", "value": "Bearer" } ]
}
```

#### Condition Fields (FieldScope + CustomField)

In the UI a condition is configured as **Field Scope** (where to look) plus **Field** (key or path within that
scope). The API stores a single `conditionField` string:

| conditionField format | Field Scope | Field | Description |
|---|---|---|---|
| `body.propertyPath` | Body | JSON path (dot-notation) | Request body, e.g. `body.amount`, `body.user.name` |
| `header.HeaderName` | Header | Header name | Request header, e.g. `header.Authorization`, `header.X-Api-Key` |
| `query.paramName` | Query parameter | Query key | Query string, e.g. `query.page`, `query.filter` |
| `route.paramName` | Route parameter | Route param name | From the mock route template (`/api/users/{id}` → `route.id`) |
| `method` | Method | (none) | HTTP method: `GET`, `POST`, etc. |
| `path` | Path | (none) | Full request path |
| `cookie.name` | Cookie | Cookie name | Request cookie, e.g. `cookie.sessionId` |

#### Condition Operators

| Operator | Description | Example |
|---|---|---|
| `equals` | Exact match (case-insensitive) | `header.Authorization` equals `Bearer valid-token` |
| `notEquals` | Negated exact match | `query.env` notEquals `prod` |
| `contains` | Substring match | `body.name` contains `John` |
| `startsWith` | Prefix match | `header.Authorization` startsWith `Bearer` |
| `endsWith` | Suffix match | `path` endsWith `/details` |
| `regex` | Regular expression | `header.User-Agent` regex `.*Chrome.*` |
| `exists` | Field is present | `header.Authorization` exists |
| `notExists` | Field is absent | `header.Authorization` notExists |
| `greaterThan` | Numeric comparison | `body.amount` greaterThan `10000` |
| `lessThan` | Numeric comparison | `body.amount` lessThan `0` |

#### Example: Auth-Based Responses

`GET /api/secure-data`:

| Kind | order | Condition | Response |
|---|---|---|---|
| Conditional | 0 | `header.Authorization` notExists | 401 `{"error": "Token required"}` |
| Conditional | 1 | `header.Authorization` equals `Bearer expired` | 403 `{"error": "Token expired"}` |
| Default | - | *(no conditional matched)* | 200 `{"data": "secret"}` |

```bash
curl http://localhost:5000/api/secure-data                                        # -> 401
curl -H "Authorization: Bearer expired" http://localhost:5000/api/secure-data     # -> 403
curl -H "Authorization: Bearer valid-token" http://localhost:5000/api/secure-data # -> 200
```

#### Example: Body-Based Responses

`POST /api/payments`:

| Kind | order | Condition | Response |
|---|---|---|---|
| Conditional | 0 | `body.amount` greaterThan `10000` | 400 `{"error": "Daily limit exceeded"}` |
| Conditional | 1 | `body.currency` equals `BTC` | 422 `{"error": "Unsupported currency"}` |
| Default | - | | 200 `{"status": "approved", "echo": "{{ request.body.currency }}"}` |

```bash
curl -X POST http://localhost:5000/api/payments -H "Content-Type: application/json" -d '{"amount": 500, "currency": "TRY"}'    # -> 200
curl -X POST http://localhost:5000/api/payments -H "Content-Type: application/json" -d '{"amount": 15000, "currency": "TRY"}'  # -> 400
curl -X POST http://localhost:5000/api/payments -H "Content-Type: application/json" -d '{"amount": 500, "currency": "BTC"}'    # -> 422
```

> The default response body and headers can use template variables such as `{{ request.body.accountType }}`
> to echo fields from the incoming request — there is no need for a separate "catch-all rule".

### Sequential Responses

Sequential mode makes a mock cycle through its `Step` responses. Each request returns the next step in `order`,
wrapping around after the last one. With `isSequential: true` and no steps the default response is served.
Sequence state is held **in-memory** and resets on application restart (and when the mock is updated).

```json
{ "kind": "Step", "order": 0, "statusCode": 500, "responseBody": "{\"error\": \"Internal Server Error\"}", "contentType": "application/json", "delayMs": null, "headers": [] }
```

#### Example: Retry Testing

`POST /api/orders` with `isSequential: true` and three steps:

| order | Status | Body |
|---|---|---|
| 0 | 500 | `{"error": "Internal Server Error"}` |
| 1 | 503 | `{"error": "Service Unavailable"}` |
| 2 | 200 | `{"orderId": "ORD-123", "status": "created"}` |

```bash
curl -X POST http://localhost:5000/api/orders   # -> 500
curl -X POST http://localhost:5000/api/orders   # -> 503
curl -X POST http://localhost:5000/api/orders   # -> 200 (success!)
curl -X POST http://localhost:5000/api/orders   # -> 500 (wrap-around)
```

#### Example: Rate Limiting

| order | Status | Body |
|---|---|---|
| 0 | 200 | `{"data": "OK"}` |
| 1 | 200 | `{"data": "OK"}` |
| 2 | 429 | `{"error": "Too Many Requests", "retryAfter": 60}` |

#### Resetting Sequences

```bash
curl -X POST http://localhost:5000/_admin/mocks/5/sequence/reset   # one mock
curl -X POST http://localhost:5000/_admin/mocks/sequence/reset-all # all mocks
```

---

## Dynamic Template Variables (Scriban)

Response bodies and header values of every response (default, conditional, step) are processed with **Scriban**. You can use full Scriban syntax: `{{ expression }}` for output, `{{ for x in items }} ... {{ end }}`, `{{ if condition }} ... {{ else }} ... {{ end }}`, and any expression.

**Backward compatibility:** Legacy `{{$variable}}` placeholders are still supported and are converted to Scriban automatically (e.g. `{{$randomUUID}}` → `{{ guid }}`).

### Template contract (what you can use)

- **request:** `request.method`, `request.path`, `request.body` (parsed JSON object when body is valid JSON — supports field navigation like `request.body.accountName`; falls back to raw string for non-JSON bodies), `request.body_raw` (always the raw string body), `request.json` (alias for parsed body; kept for backward compatibility), `request.query`, `request.headers`, `request.cookies`, `request.route`.
- **headers (top-level):** Case-insensitive header access, e.g. `headers["x-correlation-id"]`, `headers["Authorization"]`.
- **helpers:** the helpers below are available both as top-level expressions (`guid`, `random_int`, `random_alpha_numeric`, `random_username`, `random_email`) and under the `helpers.*` namespace (`helpers.guid`, `helpers.rand_int min maxInclusive`, `helpers.alphanum length`, `helpers.username`, `helpers.email domain?`).

### Helpers (use the top-level form, no parentheses)

| Expression | Description |
|---|---|
| `{{ guid }}` | Random UUID v4 |
| `{{ random_int 1 100 }}` | Random integer in [min, maxInclusive] |
| `{{ random_alpha_numeric 12 }}` | Random alphanumeric string (length 12) |
| `{{ random_username }}` | Random username (e.g. fast_tiger42) |
| `{{ random_email }}` or `{{ helpers.email "my.domain.com" }}` | Random email (default or custom domain) |

### String helpers

| Expression | Description |
|---|---|
| `{{ upper "hello" }}` | Convert string to uppercase |
| `{{ lower "HELLO" }}` | Convert string to lowercase |
| `{{ upper request.body.accountName }}` | Uppercase a field from the request body |

### Pre-generated data helpers

Ready-made random data for common domain objects — no external dependencies. All helpers return a single random value each time they are called.

#### Location & Identity

| Expression | Description | Example output |
|---|---|---|
| `{{ random_company_name }}` | Random company name | `Acme Corp` |
| `{{ random_city }}` | Random city name | `Istanbul` |
| `{{ random_country }}` | Random country name | `Germany` |
| `{{ random_address }}` | Random street address | `42 Oak Avenue, Berlin` |
| `{{ random_zip_code }}` | Random postal / zip code | `34100` |
| `{{ random_continent }}` | Random continent name | `Europe` |
| `{{ random_timezone }}` | Random IANA timezone | `Europe/Istanbul` |
| `{{ random_latitude }}` | Random latitude (decimal) | `41.0082` |
| `{{ random_longitude }}` | Random longitude (decimal) | `28.9784` |
| `{{ random_language_code }}` | Random ISO 639-1 language code | `tr` |

#### People & Authentication

| Expression | Description | Example output |
|---|---|---|
| `{{ random_job_title }}` | Random job title | `Software Engineer` |
| `{{ random_department }}` | Random department name | `Engineering` |
| `{{ random_username }}` | Random username | `swift_eagle42` |
| `{{ random_password }}` | Random mock password | `Xk9mP2!b` |
| `{{ random_age }}` | Random age (18–80) | `34` |
| `{{ random_birthdate }}` | Random birthdate (yyyy-MM-dd) | `1990-04-15` |
| `{{ random_role }}` | Random user role | `admin` |

#### Finance & Commerce

| Expression | Description | Example output |
|---|---|---|
| `{{ random_currency_code }}` | Random ISO 4217 currency code | `TRY` |
| `{{ random_iban }}` | Random IBAN-like account number | `TR8512344831957204839217` |
| `{{ random_account_number }}` | Random bank account number | `TR33000610051978645784` |
| `{{ random_swift_code }}` | Random SWIFT/BIC code | `ISBKTRISXXX` |
| `{{ random_credit_card_number }}` | Random Luhn-valid 16-digit card number | `4532015112830366` |
| `{{ random_price }}` | Random price (decimal string) | `249.99` |
| `{{ random_stock_symbol }}` | Random stock ticker symbol | `AAPL` |
| `{{ random_transaction_type }}` | Random transaction type | `credit` |
| `{{ random_product_name }}` | Random product name | `Ultra Gadget` |

#### Business & Workflow

| Expression | Description | Example output |
|---|---|---|
| `{{ random_category }}` | Random general category | `Electronics` |
| `{{ random_status }}` | Random entity status | `active` |
| `{{ random_priority }}` | Random priority level | `high` |
| `{{ random_order_status }}` | Random order status | `shipped` |
| `{{ random_ticket_status }}` | Random support ticket status | `open` |

#### System & Technical

| Expression | Description | Example output |
|---|---|---|
| `{{ random_ip }}` | Random IPv4 address | `192.168.1.42` |
| `{{ random_mac_address }}` | Random MAC address | `00:1A:2B:3C:4D:5E` |
| `{{ random_url }}` | Random API URL | `https://mock.io/api/v1/users` |
| `{{ random_http_status_code }}` | Random HTTP status code | `200` |
| `{{ random_color }}` | Random color name | `crimson` |
| `{{ random_hex_color }}` | Random hex color code | `#3A7BD5` |
| `{{ random_file_extension }}` | Random file extension | `pdf` |
| `{{ random_mime_type }}` | Random MIME type | `application/json` |

#### Example: Full user profile using pre-generated helpers

```json
{
  "id": "{{ guid }}",
  "username": "{{ random_username }}",
  "email": "{{ random_email }}",
  "role": "{{ random_role }}",
  "age": {{ random_age }},
  "birthdate": "{{ random_birthdate }}",
  "department": "{{ random_department }}",
  "jobTitle": "{{ random_job_title }}",
  "address": {
    "street": "{{ random_address }}",
    "city": "{{ random_city }}",
    "country": "{{ random_country }}",
    "zip": "{{ random_zip_code }}",
    "timezone": "{{ random_timezone }}"
  },
  "bankAccount": {
    "iban": "{{ random_iban }}",
    "swift": "{{ random_swift_code }}",
    "currency": "{{ random_currency_code }}"
  },
  "status": "{{ random_status }}",
  "language": "{{ random_language_code }}"
}
```

### Legacy global helpers (still supported)

| Scriban | Description |
|---|---|
| `{{ guid }}`, `{{ random_int }}`, `{{ random_int 18 65 }}`, `{{ random_name }}`, `{{ random_email }}`, `{{ timestamp }}`, `{{ iso_timestamp }}`, `{{ now }}`, `{{ random_bool }}`, etc. | Same as before; see legacy docs. |

### Request context

| Expression | Description |
|---|---|
| `{{ request.method }}`, `{{ request.path }}` | HTTP method and request path |
| `{{ request.body }}` | Parsed JSON object when body is valid JSON (use `request.body.accountName` to navigate fields). Falls back to raw string for non-JSON bodies. |
| `{{ request.body.accountName }}` | Navigate a specific field in a JSON request body |
| `{{ request.body_raw }}` | Always the raw request body string, regardless of content type |
| `{{ request.json }}` | Alias for parsed body — same as `request.body` (kept for backward compatibility) |
| `{{ request.query.page }}` or `{{ request.query["tier"] }}` | Query parameter |
| `{{ request.headers["X-Api-Key"] }}` | Request header |
| `{{ request.cookies.sessionId }}` | Request cookie |
| `{{ request.route.id }}` | Route parameter (e.g. route `/api/users/{id}`) |

### Top-level headers

| Expression | Description |
|---|---|
| `{{ headers["x-correlation-id"] }}` | Header value (case-insensitive). |

### Data Buckets

Collections can have **data buckets**: named JSON data. In templates, bucket names are exposed as variables. For arrays use `random_item("bucketName")`.

Example: `{{ persons[0].name }}` or `{{ random_item("persons").name }}`.

Data bucket API: `GET/POST /_admin/collections/{collectionId}/data-buckets`, `GET/PUT/DELETE /_admin/collections/{collectionId}/data-buckets/{bucketId}`.

### Example: Full template (headers, request, helpers, loop)

```json
{
  "correlationId": "{{ headers["x-correlation-id"] }}",
  "path": "{{ request.path }}",
  "isPremium": {{ request.query["tier"] == "premium" }},
  "items": [
    {{ for i in 0..2 }}
      { "id": "{{ guid }}", "amount": {{ random_int 10 500 }} }{{ if !for.last }},{{ end }}
    {{ end }}
  ],
  "user": {
    "username": "{{ random_username }}",
    "email": "{{ random_email }}"
  }
}
```

### Example: Request echo and request.json

```json
{
  "echo": {
    "method": "{{ request.method }}",
    "path": "{{ request.path }}",
    "userId": "{{ request.route.id }}",
    "auth": "{{ request.headers["Authorization"] }}"
  },
  "requestId": "{{ guid }}",
  "bodyParsed": {{ request.json }}
}
```

### Example: JSON body field navigation (`request.body.field`)

When the request body is valid JSON, `request.body` is automatically parsed and fields can be navigated directly. Use `request.body_raw` when you need the original string.

```json
{
  "greeting": "Hello, {{ request.body.accountName }}!",
  "accountType": "{{ upper request.body.accountType }}",
  "transferId": "{{ guid }}",
  "currency": "{{ request.body.currency }}",
  "echoAmount": {{ request.body.amount }},
  "rawPayload": "{{ request.body_raw }}"
}
```

For nested JSON: `{{ request.body.user.name }}`, `{{ request.body.address.city }}`.

> Multiple occurrences of the same helper in one response produce different values (e.g. two `{{ guid }}` yield two different UUIDs).

### Template error reporting (`X-Mocklab-Template-Error`)

Template processing is all-or-nothing: if any token in the response body fails to parse or render, the **entire body is returned unprocessed** (raw template). When that happens Mocklab reports the failure instead of hiding it:

- the response carries an `X-Mocklab-Template-Error` header with the parse/render error message (truncated to 500 chars),
- the error is stored on the request log entry (`templateError` field, visible in the Request Logs detail dialog in the admin UI),
- the full error is written to the server log.

So if your response still contains literal `{{ ... }}` text, check the `X-Mocklab-Template-Error` header of that response — it points at the offending token.

> Tip: for ISO 8601 timestamps inside JSON strings prefer `{{ iso_timestamp }}` or `{{ now_fmt 'yyyy-MM-ddTHH:mm:ssZ' }}`. Raw `{{ now }}` returns a DateTime object intended for date helpers such as `date_time_add`, and its default string format is not ISO 8601.

---

## Response Delays

Add artificial latency for testing timeout handling, loading states and slow networks. `delayMs` lives on each
response, so the default, every conditional response and every sequence step can have its own delay (0-30000 ms).

```json
{
  "httpMethod": "GET",
  "route": "/api/reports/heavy",
  "isActive": true,
  "responses": [
    { "kind": "Default", "statusCode": 200, "responseBody": "{\"report\": \"data\"}", "contentType": "application/json", "delayMs": 3000 }
  ]
}
```

```bash
curl http://localhost:5000/api/reports/heavy
# Response arrives after ~3 seconds
```

A typical sequence with increasing latency:

| order | Status | delayMs |
|---|---|---|
| 0 | 200 | 100 |
| 1 | 200 | 2000 |
| 2 | 200 | 5000 |

---

## Request Logging

Every request hitting the mock server is logged to the database, whether or not it matches a mock. This is useful for debugging why requests aren't matching, verifying that requests are reaching the server, and measuring response times.

### Log Entry Model

```json
{
  "id": 49,
  "httpMethod": "GET",
  "route": "/api/users/random",
  "queryString": null,
  "requestBody": null,
  "requestHeaders": "{\"Accept\":\"*/*\",\"Host\":\"localhost:5000\"}",
  "matchedMockId": 22,
  "matchedMockDescription": "Dynamic user",
  "responseStatusCode": 200,
  "isMatched": true,
  "timestamp": "2026-02-19T08:10:32.078Z",
  "responseTimeMs": 45
}
```

### Querying Logs

```bash
# All logs (paginated)
curl "http://localhost:5000/_admin/logs?page=1&pageSize=20"

# Only unmatched requests (debug "why 404?")
curl "http://localhost:5000/_admin/logs?isMatched=false"

# Only POST requests
curl "http://localhost:5000/_admin/logs?method=POST"

# Count requests in last 5 minutes
curl "http://localhost:5000/_admin/logs/count?minutes=5"

# Clear all logs
curl -X DELETE "http://localhost:5000/_admin/logs/clear"
```

### Debugging with Logs

Common scenario: *"My test keeps getting 404, but I configured the mock."*

1. Check logs with `isMatched=false`
2. Compare the logged `route` with your mock's route
3. Common issues: typo in path, wrong HTTP method, query/body filter mismatch

---

## CRUD Examples

### Create a Mock

```http
POST /_admin/mocks
Content-Type: application/json

{
  "httpMethod": "GET",
  "route": "/api/products",
  "description": "Product list",
  "isActive": true,
  "responses": [
    {
      "kind": "Default",
      "statusCode": 200,
      "responseBody": "{\"products\": [{\"id\": 1, \"name\": \"Laptop\"}]}",
      "contentType": "application/json"
    }
  ]
}
```

### Update a Mock

`PUT` replaces the mock and **all** of its responses; send the complete list.

```http
PUT /_admin/mocks/1
Content-Type: application/json

{
  "httpMethod": "GET",
  "route": "/api/products",
  "description": "Updated product list",
  "isActive": true,
  "responses": [
    { "kind": "Default", "statusCode": 200, "responseBody": "{\"products\": [{\"id\": 1, \"name\": \"Updated Laptop\"}]}", "contentType": "application/json" },
    { "kind": "Conditional", "order": 0, "conditionField": "query.page", "conditionOperator": "greaterThan", "conditionValue": "1",
      "statusCode": 200, "responseBody": "{\"products\": []}", "contentType": "application/json" }
  ]
}
```

### Toggle Active/Inactive

```http
PATCH /_admin/mocks/1/toggle
```

Response:
```json
{
  "id": 1,
  "isActive": false,
  "message": "Mock deactivated"
}
```

### Delete a Mock

```http
DELETE /_admin/mocks/1
```

### Clear All Mocks

```http
DELETE /_admin/mocks/clear
```

Response:
```json
{
  "message": "All mock responses deleted",
  "deletedCount": 5
}
```

## Import

### From cURL

Parses a cURL command and creates a mock response from it:

```http
POST /_admin/mocks/import/curl
Content-Type: application/json

{
  "curl": "curl -X GET https://api.example.com/users -H 'Accept: application/json'"
}
```

### From OpenAPI / Swagger

Parses an OpenAPI JSON spec and creates mock responses for each endpoint:

```http
POST /_admin/mocks/import/openapi
Content-Type: application/json

{
  "openApiJson": "{ ... OpenAPI 3.0 spec ... }"
}
```

Response:
```json
{
  "message": "Successfully imported 12 mock response(s) from OpenAPI specification.",
  "importedCount": 12,
  "mocks": [ ... ]
}
```

---

## Using Mock Responses

Any request that is not an admin route is handled by the catch-all controller and matched against active mocks.

If `RoutePrefix` is configured (e.g. `"mock"`), only requests under that prefix are intercepted. The prefix is stripped before matching.

| RoutePrefix | Request | Matches Mock Route |
|---|---|---|
| `""` | `GET /api/users` | `/api/users` |
| `"mock"` | `GET /mock/api/users` | `/api/users` |

### Request Processing Pipeline

When a request arrives at the catch-all controller:

```
1. Route matching      -> Find the mock by method + route (exact, parametric, contains)
2. Response resolution -> isSequential ? next Step : first matching Conditional, else Default
3. Headers             -> Write the response's headers (values are templates)
4. Delay               -> Apply the response's delayMs
5. Template processing -> Render the response body with Scriban
6. Logging             -> Log request details to database
7. Response            -> Return processed response
```

### Examples

**List endpoint:**

```http
GET /api/users
```
```json
{
  "users": [
    { "id": 1, "name": "John Doe" },
    { "id": 2, "name": "Jane Smith" }
  ]
}
```

**With query string:**

```http
GET /api/products?category=electronics
```
```json
{
  "products": [
    { "id": 1, "name": "Laptop", "category": "electronics" }
  ]
}
```

**POST request:**

```http
POST /api/users
Content-Type: application/json

{ "name": "New User", "email": "new@example.com" }
```

Response (201):
```json
{
  "id": 3,
  "name": "New User",
  "message": "User created successfully"
}
```

**No match found:**

If no mock matches the request, a 404 is returned with details:

```json
{
  "error": "Mock response not found",
  "request": {
    "method": "GET",
    "path": "/api/unknown",
    "queryString": "",
    "body": null
  },
  "message": "No mock response found for this request. Please add a mock response to the database.",
  "timestamp": "2026-02-16T10:00:00Z"
}
```

## Route Matching Logic

Matching is performed in two phases:

### Phase 1: Exact Match

The request path is compared directly to the mock's `route` field.

```
Request:  GET /api/users
Mock:     route = "/api/users"  ->  Match
```

### Phase 2: Contains Fallback

If no exact match is found, mocks whose `route` is **contained within** the request path are matched.

```
Request:  GET /api/users/123/orders
Mock:     route = "/api/users"  ->  Match (path contains route)
```

### Additional Filters

After a route match is found, these filters are applied in order:

1. **HTTP Method** -- Must match exactly
2. **Query String** -- If the request has a query string, mocks with a matching query string are preferred. Mocks without a query string defined will also match (wildcard behavior).
3. **Request Body** -- If the request has a body, mocks with a matching body are preferred. Mocks without a body defined will also match (wildcard behavior).
4. **IsActive** -- Must be `true`

The first mock that passes all filters is returned.
