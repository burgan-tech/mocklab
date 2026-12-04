import { Button } from 'primereact/button';
import { Dropdown } from 'primereact/dropdown';
import { InputText } from 'primereact/inputtext';
import { InputNumber } from 'primereact/inputnumber';
import { JsonBodyEditor } from '../JsonBodyEditor';
import { HttpStatusCodeInput } from '../HttpStatusCodeInput';
import {
  RESPONSE_KIND,
  contentTypeOptions,
  operatorOptions,
  fieldScopeOptions,
  commonHeaderOptions,
  getCustomFieldPlaceholder
} from '../../utils/responseVariants';

/**
 * Editor for a single response (default, conditional or sequence step): status, content type, delay, headers and
 * body. Conditional responses additionally show the condition row. Controlled: `value` in, `onChange(next)` out.
 */
export function ResponseEditor({ value, onChange, kind, toastRef, onOpenTemplates, bodyHeight = 180, editorKey }) {
  const response = value || {};
  const set = (patch) => onChange({ ...response, ...patch });
  const headers = Array.isArray(response.headers) ? response.headers : [];
  const setHeaders = (next) => set({ headers: next });

  const noValueOperator = response.conditionOperator === 'exists' || response.conditionOperator === 'notExists';
  const noCustomField = response.fieldScope === 'method' || response.fieldScope === 'path';

  return (
    <div className="grid">
      {kind === RESPONSE_KIND.Conditional && (
        <>
          <div className="col-12">
            <span className="text-sm font-semibold text-color-secondary">When</span>
          </div>
          <div className="col-12 md:col-3">
            <div className="field mb-2">
              <label className="text-sm font-medium mb-1 block">Field Scope</label>
              <Dropdown
                value={response.fieldScope ?? 'body'}
                options={fieldScopeOptions}
                onChange={(e) => set({ fieldScope: e.value })}
                className="w-full"
              />
            </div>
          </div>
          <div className="col-12 md:col-3">
            <div className="field mb-2">
              <label className="text-sm font-medium mb-1 block">Field</label>
              <InputText
                value={response.customField ?? ''}
                onChange={(e) => set({ customField: e.target.value })}
                placeholder={getCustomFieldPlaceholder(response.fieldScope)}
                disabled={noCustomField}
                className="w-full"
              />
            </div>
          </div>
          <div className="col-12 md:col-3">
            <div className="field mb-2">
              <label className="text-sm font-medium mb-1 block">Operator</label>
              <Dropdown
                value={response.conditionOperator || 'equals'}
                options={operatorOptions}
                onChange={(e) => set({ conditionOperator: e.value })}
                className="w-full"
              />
            </div>
          </div>
          <div className="col-12 md:col-3">
            <div className="field mb-2">
              <label className="text-sm font-medium mb-1 block">Value</label>
              <InputText
                value={response.conditionValue || ''}
                onChange={(e) => set({ conditionValue: e.target.value })}
                placeholder="Match value"
                disabled={noValueOperator}
                className="w-full"
              />
            </div>
          </div>
          <div className="col-12">
            <span className="text-sm font-semibold text-color-secondary">Respond with</span>
          </div>
        </>
      )}

      <div className="col-12 md:col-4">
        <div className="field mb-2">
          <label className="text-sm font-medium mb-1 block">Status Code</label>
          <HttpStatusCodeInput
            value={response.statusCode ?? 200}
            onChange={(statusCode) => set({ statusCode })}
            className="w-full"
          />
        </div>
      </div>
      <div className="col-12 md:col-4">
        <div className="field mb-2">
          <label className="text-sm font-medium mb-1 block">Content Type</label>
          <Dropdown
            value={response.contentType || 'application/json'}
            options={contentTypeOptions}
            onChange={(e) => set({ contentType: e.value })}
            editable
            className="w-full"
          />
        </div>
      </div>
      <div className="col-12 md:col-4">
        <div className="field mb-2">
          <label className="text-sm font-medium mb-1 block">Delay (ms)</label>
          <InputNumber
            value={response.delayMs}
            onValueChange={(e) => set({ delayMs: e.value ?? null })}
            min={0}
            max={30000}
            placeholder="Optional"
            className="w-full"
          />
        </div>
      </div>

      <div className="col-12">
        <div className="field mb-2">
          <label className="text-sm font-medium mb-1 block">Headers</label>
          <div className="flex flex-column gap-2">
            {headers.map((h, i) => (
              <div key={i} className="flex align-items-center gap-2 flex-wrap">
                <Dropdown
                  value={h.key || ''}
                  options={commonHeaderOptions}
                  onChange={(e) => setHeaders(headers.map((x, j) => (j === i ? { ...x, key: e.value ?? '' } : x)))}
                  placeholder="Header name"
                  editable
                  className="flex-grow-1"
                  style={{ minWidth: '10rem' }}
                />
                <InputText
                  value={h.value || ''}
                  onChange={(e) => setHeaders(headers.map((x, j) => (j === i ? { ...x, value: e.target.value } : x)))}
                  placeholder="Value (templates allowed)"
                  className="flex-grow-1"
                  style={{ minWidth: '10rem' }}
                />
                <Button
                  type="button"
                  icon="pi pi-trash"
                  rounded text severity="danger" size="small"
                  onClick={() => setHeaders(headers.filter((_, j) => j !== i))}
                  tooltip="Remove header"
                />
              </div>
            ))}
            <div>
              <Button
                type="button"
                label="Add header"
                icon="pi pi-plus"
                size="small"
                outlined
                onClick={() => setHeaders([...headers, { key: '', value: '' }])}
              />
            </div>
          </div>
        </div>
      </div>

      <div className="col-12">
        <div className="field mb-0">
          <div className="flex align-items-center justify-content-between mb-1">
            <label className="text-sm font-medium mb-1 block">Response Body</label>
            {onOpenTemplates && (
              <Button type="button" label="Variables" icon="pi pi-info-circle" link size="small" className="p-0" onClick={onOpenTemplates} />
            )}
          </div>
          <JsonBodyEditor
            key={editorKey}
            value={response.responseBody || ''}
            onChange={(v) => set({ responseBody: v ?? '' })}
            height={bodyHeight}
            toastRef={toastRef}
            autoBeautify={true}
          />
        </div>
      </div>
    </div>
  );
}

export default ResponseEditor;
