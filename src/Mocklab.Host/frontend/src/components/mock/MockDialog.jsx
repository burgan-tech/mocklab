import { useEffect, useState } from 'react';
import { Dialog } from 'primereact/dialog';
import { Button } from 'primereact/button';
import { InputText } from 'primereact/inputtext';
import { Dropdown } from 'primereact/dropdown';
import { Checkbox } from 'primereact/checkbox';
import { Message } from 'primereact/message';
import { Badge } from 'primereact/badge';
import { Divider } from 'primereact/divider';
import { TabView, TabPanel } from 'primereact/tabview';
import { JsonBodyEditor } from '../JsonBodyEditor';
import { ResponseEditor } from './ResponseEditor';
import { RESPONSE_KIND, httpMethodOptions, newResponse, toApiMock, buildConditionField } from '../../utils/responseVariants';

/**
 * Create / edit dialog for a mock. Owns a draft copy of `initialMock` (UI shape) while open and hands the API
 * payload to `onSave`. The same ResponseEditor renders the default response, every conditional response and
 * every sequence step.
 */
export function MockDialog({ visible, initialMock, isEditMode, collections, onHide, onSave, onOpenTemplates, toastRef }) {
  const [draft, setDraft] = useState(initialMock);
  const [activeTab, setActiveTab] = useState(0);

  useEffect(() => {
    if (visible) {
      setDraft(initialMock);
      setActiveTab(0);
    }
  }, [visible, initialMock]);

  if (!draft) return null;

  const set = (patch) => setDraft((prev) => ({ ...prev, ...patch }));
  const editorKey = `mock-${draft.id ?? 'new'}`;

  const updateListItem = (listName, index, next) =>
    set({ [listName]: draft[listName].map((r, i) => (i === index ? next : r)) });
  const removeListItem = (listName, index) =>
    set({ [listName]: draft[listName].filter((_, i) => i !== index) });
  const moveListItem = (listName, index, direction) => {
    const items = [...draft[listName]];
    const target = index + direction;
    if (target < 0 || target >= items.length) return;
    [items[index], items[target]] = [items[target], items[index]];
    set({ [listName]: items });
  };

  const save = () => {
    if (!draft.route?.trim()) {
      toastRef?.current?.show({ severity: 'warn', summary: 'Warning', detail: 'Please enter a route', life: 3000 });
      return;
    }
    const incomplete = draft.conditionals.findIndex((r) => !buildConditionField(r.fieldScope, r.customField));
    if (incomplete >= 0) {
      setActiveTab(1);
      toastRef?.current?.show({
        severity: 'warn', summary: 'Warning', life: 4000,
        detail: `Conditional response ${incomplete + 1} needs a field to compare`
      });
      return;
    }
    onSave(toApiMock(draft));
  };

  const footer = (
    <>
      <Button label="Cancel" icon="pi pi-times" outlined severity="secondary" onClick={onHide} />
      <Button label="Save" icon="pi pi-check" onClick={save} />
    </>
  );

  const folderOptions = [
    { label: 'Uncategorized', value: null },
    ...(collections.find((c) => c.id === draft.collectionId)?.folders || []).map((f) => ({ label: f.name, value: f.id }))
  ];

  const renderListHeader = (listName, index, label, badgeSeverity) => (
    <div className="flex align-items-center justify-content-between mb-2">
      <div className="flex align-items-center gap-2">
        <Badge value={index + 1} severity={badgeSeverity} />
        <span className="font-semibold text-sm">{label} {index + 1}</span>
      </div>
      <div className="flex gap-1">
        <Button icon="pi pi-arrow-up" rounded text size="small" disabled={index === 0}
          onClick={() => moveListItem(listName, index, -1)} tooltip="Move up" />
        <Button icon="pi pi-arrow-down" rounded text size="small" disabled={index === draft[listName].length - 1}
          onClick={() => moveListItem(listName, index, 1)} tooltip="Move down" />
        <Button icon="pi pi-trash" rounded text severity="danger" size="small"
          onClick={() => removeListItem(listName, index)} tooltip="Remove" />
      </div>
    </div>
  );

  return (
    <Dialog
      visible={visible}
      style={{ width: 'min(900px, 95vw)' }}
      header={isEditMode ? 'Edit Mock Response' : 'New Mock Response'}
      modal
      className="p-fluid"
      footer={footer}
      onHide={onHide}
      breakpoints={{ '960px': '90vw', '641px': '95vw' }}
    >
      <TabView activeIndex={activeTab} onTabChange={(e) => setActiveTab(e.index)}>
        {/* Tab 1: request matching + default response */}
        <TabPanel header="Request & Default" leftIcon="pi pi-cog mr-2">
          <div className="grid">
            <div className="col-12">
              <h4 className="mt-0 mb-2 font-medium text-color-secondary">Route definition</h4>
            </div>
            <div className="col-12 md:col-4">
              <div className="field">
                <label htmlFor="httpMethod">HTTP Method <span className="text-red-500">*</span></label>
                <Dropdown id="httpMethod" value={draft.httpMethod || ''} options={httpMethodOptions}
                  onChange={(e) => set({ httpMethod: e.value })} placeholder="Select HTTP method" />
              </div>
            </div>
            <div className="col-12 md:col-8">
              <div className="field">
                <label htmlFor="route">Route Pattern <span className="text-red-500">*</span></label>
                <InputText id="route" value={draft.route || ''} onChange={(e) => set({ route: e.target.value })}
                  placeholder="e.g., /api/users/{id}" required />
                <small>Use {'{parameter}'} for path parameters</small>
              </div>
            </div>
            <div className="col-12">
              <div className="field">
                <label htmlFor="description">Description</label>
                <InputText id="description" value={draft.description || ''} onChange={(e) => set({ description: e.target.value })}
                  placeholder="Brief description of this mock response" />
              </div>
            </div>
            <div className="col-12 md:col-4">
              <div className="field">
                <label htmlFor="queryString">Query Parameter</label>
                <InputText id="queryString" value={draft.queryString || ''}
                  onChange={(e) => set({ queryString: e.target.value || null })} placeholder="e.g., ?page=1&size=10" />
              </div>
            </div>
            <div className="col-12 md:col-4">
              <div className="field">
                <label htmlFor="collectionId">Collection</label>
                <Dropdown id="collectionId" value={draft.collectionId}
                  options={collections.map((c) => ({ label: c.name, value: c.id }))}
                  onChange={(e) => set({ collectionId: e.value ?? null, folderId: null })}
                  placeholder="No collection" showClear />
              </div>
            </div>
            <div className="col-12 md:col-4">
              <div className="field">
                <label htmlFor="folderId">Folder</label>
                <Dropdown id="folderId" value={draft.folderId ?? null} options={folderOptions}
                  onChange={(e) => set({ folderId: e.value ?? null })}
                  placeholder="Uncategorized (optional)" showClear disabled={!draft.collectionId} />
              </div>
            </div>
            <div className="col-12">
              <div className="field">
                <div className="flex align-items-center justify-content-between mb-1">
                  <label htmlFor="requestBody">Request Body (optional, must be contained in the incoming body)</label>
                </div>
                <JsonBodyEditor
                  key={`${editorKey}-request`}
                  value={draft.requestBody || ''}
                  onChange={(v) => set({ requestBody: v || null })}
                  height={120}
                  toastRef={toastRef}
                  autoBeautify={true}
                />
              </div>
            </div>
            <div className="col-12">
              <div className="field-checkbox">
                <Checkbox inputId="isActive" checked={draft.isActive || false} onChange={(e) => set({ isActive: e.checked })} />
                <label htmlFor="isActive" className="ml-2 font-semibold">Active</label>
              </div>
            </div>

            <div className="col-12 mt-2">
              <Divider />
              <h4 className="mb-1 font-medium text-color-secondary">Default response</h4>
              <p className="text-sm text-color-secondary mt-0 mb-2">
                Returned when no conditional response matches (or when sequential mode has no steps).
              </p>
              <ResponseEditor
                kind={RESPONSE_KIND.Default}
                value={draft.defaultResponse}
                onChange={(next) => set({ defaultResponse: next })}
                toastRef={toastRef}
                onOpenTemplates={onOpenTemplates}
                bodyHeight={220}
                editorKey={`${editorKey}-default`}
              />
            </div>
          </div>
        </TabPanel>

        {/* Tab 2: conditional responses */}
        <TabPanel
          header={<span>Conditional Responses{draft.conditionals.length > 0 && <Badge value={draft.conditionals.length} severity="info" className="ml-2" />}</span>}
          leftIcon="pi pi-sitemap mr-2"
        >
          <div className="flex align-items-center justify-content-between mb-3">
            <p className="text-color-secondary m-0 text-sm">
              Evaluated top to bottom; the first match wins. When none match, the default response is returned.
            </p>
            <Button label="Add Response" icon="pi pi-plus" size="small" severity="info"
              onClick={() => set({ conditionals: [...draft.conditionals, newResponse(RESPONSE_KIND.Conditional)] })} />
          </div>
          {draft.isSequential && (
            <Message severity="warn" text="Sequential mode is enabled: conditional responses are not evaluated." className="w-full mb-3" />
          )}
          {draft.conditionals.length === 0 && (
            <Message severity="info" text="No conditional responses. The default response will always be used." className="w-full" />
          )}
          {draft.conditionals.map((response, index) => (
            <div key={index} className="surface-ground border-round p-3 mb-3">
              {renderListHeader('conditionals', index, 'Response', 'info')}
              <ResponseEditor
                kind={RESPONSE_KIND.Conditional}
                value={response}
                onChange={(next) => updateListItem('conditionals', index, next)}
                toastRef={toastRef}
                onOpenTemplates={onOpenTemplates}
                bodyHeight={160}
                editorKey={`${editorKey}-cond-${index}`}
              />
            </div>
          ))}
        </TabPanel>

        {/* Tab 3: sequence steps */}
        <TabPanel
          header={<span>Sequence{draft.isSequential && draft.steps.length > 0 && <Badge value={draft.steps.length} severity="help" className="ml-2" />}</span>}
          leftIcon="pi pi-replay mr-2"
        >
          <div className="flex align-items-center justify-content-between mb-3">
            <div className="flex align-items-center">
              <Checkbox inputId="isSequential" checked={draft.isSequential || false} onChange={(e) => set({ isSequential: e.checked })} />
              <label htmlFor="isSequential" className="ml-2 font-semibold">Enable Sequential Mode</label>
            </div>
            <Button label="Add Step" icon="pi pi-plus" size="small" severity="help" disabled={!draft.isSequential}
              onClick={() => set({ steps: [...draft.steps, newResponse(RESPONSE_KIND.Step)] })} />
          </div>
          <p className="text-color-secondary text-sm mt-0 mb-3">
            When enabled, each request returns the next step and wraps around after the last one.
            Conditional responses are skipped; with no steps the default response is used.
          </p>
          {!draft.isSequential && (
            <Message severity="info" text="Enable sequential mode to configure response steps." className="w-full" />
          )}
          {draft.isSequential && draft.steps.length === 0 && (
            <Message severity="warn" text="No steps defined. Add at least one step, otherwise the default response is served." className="w-full" />
          )}
          {draft.isSequential && draft.steps.map((response, index) => (
            <div key={index} className="surface-ground border-round p-3 mb-3">
              {renderListHeader('steps', index, 'Step', 'help')}
              <ResponseEditor
                kind={RESPONSE_KIND.Step}
                value={response}
                onChange={(next) => updateListItem('steps', index, next)}
                toastRef={toastRef}
                onOpenTemplates={onOpenTemplates}
                bodyHeight={160}
                editorKey={`${editorKey}-step-${index}`}
              />
            </div>
          ))}
        </TabPanel>
      </TabView>
    </Dialog>
  );
}

export default MockDialog;
