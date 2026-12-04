/**
 * Shared vocabulary and converters for a mock's responses.
 *
 * API shape (ResponseVariant): { kind: 'Default' | 'Conditional' | 'Step', order, conditionField, conditionOperator,
 * conditionValue, statusCode, responseBody, contentType, delayMs, headers: [{ key, value }] }
 *
 * UI shape: the same fields plus `fieldScope` + `customField` (the two halves of conditionField) on conditional
 * responses; the mock itself carries `defaultResponse`, `conditionals[]` and `steps[]` instead of `responses[]`.
 */

export const RESPONSE_KIND = Object.freeze({
  Default: 'Default',
  Conditional: 'Conditional',
  Step: 'Step'
});

export const httpMethodOptions = ['GET', 'POST', 'PUT', 'DELETE', 'PATCH', 'HEAD', 'OPTIONS']
  .map((m) => ({ label: m, value: m }));

export const contentTypeOptions = [
  'application/json',
  'application/xml',
  'text/plain',
  'text/html',
  'application/x-www-form-urlencoded'
].map((c) => ({ label: c, value: c }));

export const operatorOptions = [
  { label: 'Equals', value: 'equals' },
  { label: 'Not Equals', value: 'notEquals' },
  { label: 'Contains', value: 'contains' },
  { label: 'Starts With', value: 'startsWith' },
  { label: 'Ends With', value: 'endsWith' },
  { label: 'Regex', value: 'regex' },
  { label: 'Exists', value: 'exists' },
  { label: 'Not Exists', value: 'notExists' },
  { label: 'Greater Than', value: 'greaterThan' },
  { label: 'Less Than', value: 'lessThan' }
];

export const fieldScopeOptions = [
  { label: 'Body', value: 'body' },
  { label: 'Header', value: 'header' },
  { label: 'Query parameter', value: 'query' },
  { label: 'Route parameter', value: 'route' },
  { label: 'Method', value: 'method' },
  { label: 'Path', value: 'path' },
  { label: 'Cookie', value: 'cookie' }
];

export const commonHeaderOptions = [
  'Content-Type',
  'Authorization',
  'Cache-Control',
  'X-Request-Id',
  'Location',
  'ETag',
  'X-RateLimit-Limit',
  'X-RateLimit-Remaining',
  'Access-Control-Allow-Origin'
].map((h) => ({ label: h, value: h }));

export const getCustomFieldPlaceholder = (fieldScope) => {
  switch ((fieldScope || '').toLowerCase()) {
    case 'body': return 'e.g. data.name, user.address.city';
    case 'header': return 'e.g. Authorization, X-Api-Key';
    case 'query': return 'e.g. page, filter';
    case 'route': return 'e.g. id, reference';
    case 'method': return 'N/A';
    case 'path': return 'N/A';
    case 'cookie': return 'e.g. sessionId';
    default: return 'Field name or path';
  }
};

const SCOPE_PREFIXES = [
  ['body', 'body.'],
  ['header', 'header.'],
  ['query', 'query.'],
  ['route', 'route.'],
  ['cookie', 'cookie.']
];

/** Splits an API conditionField ("header.X-Api-Key") into { fieldScope, customField } for the editor. */
export const parseConditionField = (conditionField) => {
  const s = (conditionField || '').trim();
  if (!s) return { fieldScope: 'body', customField: '' };
  for (const [scope, prefix] of SCOPE_PREFIXES) {
    if (s.toLowerCase().startsWith(prefix)) return { fieldScope: scope, customField: s.slice(prefix.length) };
  }
  if (s.toLowerCase() === 'method') return { fieldScope: 'method', customField: '' };
  if (s.toLowerCase() === 'path') return { fieldScope: 'path', customField: '' };
  return { fieldScope: 'body', customField: s };
};

/** Joins editor halves back into the API conditionField. */
export const buildConditionField = (fieldScope, customField) => {
  const scope = (fieldScope || 'body').toLowerCase();
  const custom = (customField || '').trim();
  if (scope === 'method' || scope === 'path') return scope;
  const prefix = SCOPE_PREFIXES.find(([s]) => s === scope)?.[1] ?? 'body.';
  return custom ? `${prefix}${custom}` : '';
};

/** A blank response of the given kind in UI shape. */
export const newResponse = (kind = RESPONSE_KIND.Default) => ({
  kind,
  order: 0,
  statusCode: 200,
  responseBody: '',
  contentType: 'application/json',
  delayMs: null,
  headers: [],
  fieldScope: 'body',
  customField: '',
  conditionOperator: 'equals',
  conditionValue: ''
});

/** A blank mock in UI shape. */
export const emptyMock = () => ({
  httpMethod: 'GET',
  route: '',
  queryString: null,
  requestBody: null,
  description: '',
  collectionId: null,
  folderId: null,
  isSequential: false,
  isActive: true,
  defaultResponse: newResponse(RESPONSE_KIND.Default),
  conditionals: [],
  steps: []
});

const kindOf = (response) => (response?.kind || '').toLowerCase();

const toUiResponse = (apiResponse) => ({
  ...newResponse(apiResponse.kind),
  ...apiResponse,
  headers: Array.isArray(apiResponse.headers)
    ? apiResponse.headers.map((h) => ({ key: h.key || '', value: h.value || '' }))
    : [],
  ...(kindOf(apiResponse) === 'conditional' ? parseConditionField(apiResponse.conditionField) : {})
});

/** API mock (with responses[]) → UI mock (defaultResponse / conditionals / steps). */
export const fromApiMock = (apiMock) => {
  const responses = Array.isArray(apiMock.responses) ? apiMock.responses : [];
  const byOrder = (a, b) => (a.order ?? 0) - (b.order ?? 0);
  const { responses: _ignored, ...rest } = apiMock;
  const defaultApi = responses.find((r) => kindOf(r) === 'default');
  return {
    ...emptyMock(),
    ...rest,
    defaultResponse: defaultApi ? toUiResponse(defaultApi) : newResponse(RESPONSE_KIND.Default),
    conditionals: responses.filter((r) => kindOf(r) === 'conditional').sort(byOrder).map(toUiResponse),
    steps: responses.filter((r) => kindOf(r) === 'step').sort(byOrder).map(toUiResponse)
  };
};

const cleanHeaders = (headers) => (Array.isArray(headers) ? headers : [])
  .filter((h) => h && (h.key || '').trim())
  .map((h) => ({ key: h.key.trim(), value: h.value || '' }));

const toApiResponse = (uiResponse, kind, order) => {
  const { fieldScope, customField, ...rest } = uiResponse;
  const isConditional = kind === RESPONSE_KIND.Conditional;
  return {
    ...rest,
    kind,
    order,
    conditionField: isConditional ? buildConditionField(fieldScope, customField) : null,
    conditionOperator: isConditional ? (rest.conditionOperator || 'equals') : null,
    conditionValue: isConditional ? (rest.conditionValue ?? null) : null,
    responseBody: rest.responseBody ?? '',
    contentType: rest.contentType || 'application/json',
    delayMs: rest.delayMs ?? null,
    headers: cleanHeaders(rest.headers)
  };
};

/** UI mock → API mock. List position becomes `order` (priority for conditionals, step index for steps). */
export const toApiMock = (uiMock) => {
  const { defaultResponse, conditionals, steps, ...rest } = uiMock;
  return {
    ...rest,
    folderId: rest.folderId ?? null,
    responses: [
      toApiResponse(defaultResponse || newResponse(), RESPONSE_KIND.Default, 0),
      ...(conditionals || []).map((r, i) => toApiResponse(r, RESPONSE_KIND.Conditional, i)),
      ...(steps || []).map((r, i) => toApiResponse(r, RESPONSE_KIND.Step, i))
    ]
  };
};

/** Helpers for list views working directly on API mocks. */
export const getDefaultResponse = (apiMock) => (apiMock?.responses || []).find((r) => kindOf(r) === 'default') || null;
export const countResponses = (apiMock, kind) => (apiMock?.responses || []).filter((r) => kindOf(r) === kind.toLowerCase()).length;
