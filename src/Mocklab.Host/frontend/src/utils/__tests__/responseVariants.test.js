import { describe, it, expect } from 'vitest';
import {
  RESPONSE_KIND,
  parseConditionField,
  buildConditionField,
  newResponse,
  emptyMock,
  fromApiMock,
  toApiMock,
  getDefaultResponse,
  countResponses
} from '../responseVariants.js';

describe('parseConditionField', () => {
  it.each([
    ['body.user.name', 'body', 'user.name'],
    ['HEADER.X-Api-Key', 'header', 'X-Api-Key'],
    ['query.page', 'query', 'page'],
    ['route.id', 'route', 'id'],
    ['cookie.sid', 'cookie', 'sid'],
    ['method', 'method', ''],
    ['Path', 'path', ''],
    ['amount', 'body', 'amount'],
    ['  body.x  ', 'body', 'x']
  ])('%s → scope %s, field %s', (input, scope, field) => {
    expect(parseConditionField(input)).toEqual({ fieldScope: scope, customField: field });
  });

  it('defaults to an empty body field', () => {
    expect(parseConditionField('')).toEqual({ fieldScope: 'body', customField: '' });
    expect(parseConditionField(null)).toEqual({ fieldScope: 'body', customField: '' });
  });
});

describe('buildConditionField', () => {
  it('joins scope and field and ignores the field for method/path', () => {
    expect(buildConditionField('header', ' X-Key ')).toBe('header.X-Key');
    expect(buildConditionField('Route', 'id')).toBe('route.id');
    expect(buildConditionField('method', 'ignored')).toBe('method');
    expect(buildConditionField('path', '')).toBe('path');
  });

  it('returns an empty string when the field is blank so the API rejects it', () => {
    expect(buildConditionField('body', '  ')).toBe('');
    expect(buildConditionField(undefined, '')).toBe('');
  });

  it('falls back to body for unknown scopes', () => {
    expect(buildConditionField('bogus', 'x')).toBe('body.x');
  });

  it('round-trips every scope', () => {
    for (const field of ['body.a.b', 'header.Authorization', 'query.q', 'route.id', 'cookie.s', 'method', 'path']) {
      const { fieldScope, customField } = parseConditionField(field);
      expect(buildConditionField(fieldScope, customField)).toBe(field);
    }
  });
});

const apiMock = {
  id: 5,
  httpMethod: 'POST',
  route: '/api/orders',
  collectionId: 2,
  isSequential: false,
  isActive: true,
  responses: [
    { kind: 'Step', order: 1, statusCode: 503, responseBody: 'b', contentType: 'application/json', headers: null },
    { kind: 'Conditional', order: 2, conditionField: 'header.X-Env', conditionOperator: 'equals', conditionValue: 'prod',
      statusCode: 403, responseBody: 'no', contentType: 'application/json', headers: [{ key: 'Retry-After', value: '1' }] },
    { kind: 'default', order: 0, statusCode: 201, responseBody: '{}', contentType: 'application/json', delayMs: 50,
      headers: [{ key: 'Location' }] },
    { kind: 'Conditional', order: 0, conditionField: 'route.id', conditionOperator: 'equals', conditionValue: '0',
      statusCode: 404, responseBody: 'nf', contentType: 'application/json', headers: [] },
    { kind: 'Step', order: 0, statusCode: 500, responseBody: 'a', contentType: 'application/json', headers: [] }
  ]
};

describe('fromApiMock', () => {
  const ui = fromApiMock(apiMock);

  it('keeps the mock fields and drops responses[]', () => {
    expect(ui.id).toBe(5);
    expect(ui.route).toBe('/api/orders');
    expect(ui).not.toHaveProperty('responses');
  });

  it('extracts the default (case-insensitively) and normalises its headers', () => {
    expect(ui.defaultResponse.statusCode).toBe(201);
    expect(ui.defaultResponse.delayMs).toBe(50);
    expect(ui.defaultResponse.headers).toEqual([{ key: 'Location', value: '' }]);
  });

  it('sorts conditionals and steps by order and splits the condition field', () => {
    expect(ui.conditionals.map((c) => c.statusCode)).toEqual([404, 403]);
    expect(ui.conditionals[1]).toMatchObject({ fieldScope: 'header', customField: 'X-Env', conditionValue: 'prod' });
    expect(ui.steps.map((s) => s.responseBody)).toEqual(['a', 'b']);
    expect(ui.steps[1].headers).toEqual([]);
    expect(ui.steps[0].fieldScope).toBe('body'); // blank template fields, never parsed
  });

  it('supplies a blank default when the API mock has none', () => {
    const noDefault = fromApiMock({ httpMethod: 'GET', route: '/x', responses: [] });
    expect(noDefault.defaultResponse).toEqual(newResponse(RESPONSE_KIND.Default));
    expect(noDefault.conditionals).toEqual([]);
    expect(noDefault.steps).toEqual([]);
    expect(fromApiMock({ httpMethod: 'GET', route: '/x' }).defaultResponse.statusCode).toBe(200);
  });
});

describe('toApiMock', () => {
  it('turns list position into order and nulls condition fields outside conditionals', () => {
    const ui = {
      ...emptyMock(),
      route: '/r',
      defaultResponse: { ...newResponse(), statusCode: 204, order: 99, conditionValue: 'stale' },
      conditionals: [
        { ...newResponse(RESPONSE_KIND.Conditional), fieldScope: 'query', customField: 'page', conditionOperator: 'greaterThan', conditionValue: '1', order: 7 },
        { ...newResponse(RESPONSE_KIND.Conditional), fieldScope: 'method', customField: '', conditionOperator: '', conditionValue: undefined }
      ],
      steps: [{ ...newResponse(RESPONSE_KIND.Step), statusCode: 500, order: 3 }]
    };

    const api = toApiMock(ui);

    expect(api).not.toHaveProperty('defaultResponse');
    expect(api.folderId).toBeNull();
    expect(api.responses.map((r) => [r.kind, r.order])).toEqual([
      ['Default', 0], ['Conditional', 0], ['Conditional', 1], ['Step', 0]
    ]);
    expect(api.responses[0]).toMatchObject({ statusCode: 204, conditionField: null, conditionOperator: null, conditionValue: null });
    expect(api.responses[1]).toMatchObject({ conditionField: 'query.page', conditionOperator: 'greaterThan', conditionValue: '1' });
    expect(api.responses[2]).toMatchObject({ conditionField: 'method', conditionOperator: 'equals', conditionValue: null });
    expect(api.responses[3]).toMatchObject({ statusCode: 500, conditionField: null });
    for (const r of api.responses) {
      expect(r).not.toHaveProperty('fieldScope');
      expect(r).not.toHaveProperty('customField');
    }
  });

  it('cleans headers and fills body/content-type defaults', () => {
    const ui = {
      ...emptyMock(),
      defaultResponse: {
        ...newResponse(),
        responseBody: undefined,
        contentType: '',
        delayMs: undefined,
        headers: [{ key: '  X-A ', value: '1' }, { key: '   ', value: 'dropped' }, null, { key: 'X-B' }]
      }
    };

    const [def] = toApiMock(ui).responses;

    expect(def.headers).toEqual([{ key: 'X-A', value: '1' }, { key: 'X-B', value: '' }]);
    expect(def.responseBody).toBe('');
    expect(def.contentType).toBe('application/json');
    expect(def.delayMs).toBeNull();
  });

  it('survives a missing defaultResponse', () => {
    const api = toApiMock({ httpMethod: 'GET', route: '/x' });
    expect(api.responses).toHaveLength(1);
    expect(api.responses[0]).toMatchObject({ kind: 'Default', statusCode: 200 });
  });

  it('round-trips an API mock through the UI shape', () => {
    const roundTripped = toApiMock(fromApiMock(apiMock));
    const strip = (r) => ({ kind: r.kind, order: r.order, statusCode: r.statusCode, conditionField: r.conditionField, headers: r.headers });

    expect(roundTripped.responses.map(strip)).toEqual([
      { kind: 'Default', order: 0, statusCode: 201, conditionField: null, headers: [{ key: 'Location', value: '' }] },
      { kind: 'Conditional', order: 0, statusCode: 404, conditionField: 'route.id', headers: [] },
      { kind: 'Conditional', order: 1, statusCode: 403, conditionField: 'header.X-Env', headers: [{ key: 'Retry-After', value: '1' }] },
      { kind: 'Step', order: 0, statusCode: 500, conditionField: null, headers: [] },
      { kind: 'Step', order: 1, statusCode: 503, conditionField: null, headers: [] }
    ]);
  });
});

describe('list helpers', () => {
  it('find the default and count kinds case-insensitively', () => {
    expect(getDefaultResponse(apiMock).statusCode).toBe(201);
    expect(getDefaultResponse({ responses: [] })).toBeNull();
    expect(getDefaultResponse(null)).toBeNull();
    expect(countResponses(apiMock, 'conditional')).toBe(2);
    expect(countResponses(apiMock, 'Step')).toBe(2);
    expect(countResponses(undefined, 'Step')).toBe(0);
  });
});
