import { useState, useEffect, useRef, useMemo } from 'react';
import { useNavigate } from 'react-router-dom';
import { DataTable } from 'primereact/datatable';
import { Column } from 'primereact/column';
import { Button } from 'primereact/button';
import { Dialog } from 'primereact/dialog';
import { InputText } from 'primereact/inputtext';
import { InputTextarea } from 'primereact/inputtextarea';
import { Dropdown } from 'primereact/dropdown';
import { Checkbox } from 'primereact/checkbox';
import { Tag } from 'primereact/tag';
import { Toast } from 'primereact/toast';
import { Toolbar } from 'primereact/toolbar';
import { Message } from 'primereact/message';
import { IconField } from 'primereact/iconfield';
import { InputIcon } from 'primereact/inputicon';
import { ConfirmDialog, confirmDialog } from 'primereact/confirmdialog';
import { Tree } from 'primereact/tree';
import { ContextMenu } from 'primereact/contextmenu';
import { FileUpload } from 'primereact/fileupload';
import { mockService } from '../services/mockService';
import { collectionService } from '../services/collectionService';
import { folderService } from '../services/folderService';
import { MockDialog } from '../components/mock/MockDialog';
import { TemplateVariablesModal } from '../components/TemplateVariablesModal';
import { emptyMock, fromApiMock, getDefaultResponse, countResponses, RESPONSE_KIND } from '../utils/responseVariants';

export default function MockManagementPage() {
  const navigate = useNavigate();
  const [mocks, setMocks] = useState([]);
  const [collections, setCollections] = useState([]);
  const [loading, setLoading] = useState(false);
  const [mockDialog, setMockDialog] = useState(false);
  const [mock, setMock] = useState(null);
  const [selectedMocks, setSelectedMocks] = useState(null);
  const [globalFilter, setGlobalFilter] = useState('');
  const [isEditMode, setIsEditMode] = useState(false);
  const [curlDialog, setCurlDialog] = useState(false);
  const [curlCommand, setCurlCommand] = useState('');
  const [curlLoading, setCurlLoading] = useState(false);
  const [openApiDialog, setOpenApiDialog] = useState(false);
  const [openApiJson, setOpenApiJson] = useState('');
  const [openApiLoading, setOpenApiLoading] = useState(false);
  const [templateVariablesModalVisible, setTemplateVariablesModalVisible] = useState(false);
  const [sidebarVisible, setSidebarVisible] = useState(true);
  const [importCollectionDialog, setImportCollectionDialog] = useState(false);
  const [importCollectionJson, setImportCollectionJson] = useState('');
  const [importCollectionLoading, setImportCollectionLoading] = useState(false);
  const [treeSelectionKey, setTreeSelectionKey] = useState('all');
  const [treeSelectionData, setTreeSelectionData] = useState({ type: 'all' });
  const [folderDialog, setFolderDialog] = useState(false);
  const [newFolderCollectionId, setNewFolderCollectionId] = useState(null);
  const [newFolderParentId, setNewFolderParentId] = useState(null);
  const [newFolderName, setNewFolderName] = useState('');
  const [newFolderColor, setNewFolderColor] = useState('');
  const [folderDialogLoading, setFolderDialogLoading] = useState(false);
  const [contextMenuNodeKey, setContextMenuNodeKey] = useState(null);
  const [editCollectionDialog, setEditCollectionDialog] = useState(false);
  const [editCollectionId, setEditCollectionId] = useState(null);
  const [editCollectionName, setEditCollectionName] = useState('');
  const [editCollectionDescription, setEditCollectionDescription] = useState('');
  const [editCollectionColor, setEditCollectionColor] = useState('');
  const [editCollectionLoading, setEditCollectionLoading] = useState(false);
  const [editFolderDialog, setEditFolderDialog] = useState(false);
  const [editFolderId, setEditFolderId] = useState(null);
  const [editFolderName, setEditFolderName] = useState('');
  const [editFolderColor, setEditFolderColor] = useState('');
  const [editFolderCollectionId, setEditFolderCollectionId] = useState(null);
  const [editFolderParentId, setEditFolderParentId] = useState(null);
  const [editFolderLoading, setEditFolderLoading] = useState(false);
  const [newCollectionDialog, setNewCollectionDialog] = useState(false);
  const [newCollectionName, setNewCollectionName] = useState('');
  const [newCollectionDescription, setNewCollectionDescription] = useState('');
  const [newCollectionColor, setNewCollectionColor] = useState('');
  const [newCollectionLoading, setNewCollectionLoading] = useState(false);
  const [deleteFolderDialog, setDeleteFolderDialog] = useState(false);
  const [deleteFolderId, setDeleteFolderId] = useState(null);
  const [deleteFolderCollectionId, setDeleteFolderCollectionId] = useState(null);
  const [deleteFolderMockCount, setDeleteFolderMockCount] = useState(0);
  const [deleteFolderMoveToCollectionId, setDeleteFolderMoveToCollectionId] = useState(null);
  const [deleteFolderMoveToFolderId, setDeleteFolderMoveToFolderId] = useState(null);
  const [deleteFolderAlsoDeleteMocks, setDeleteFolderAlsoDeleteMocks] = useState(false);
  const [deleteFolderLoading, setDeleteFolderLoading] = useState(false);
  const [deleteCollectionDialog, setDeleteCollectionDialog] = useState(false);
  const [deleteCollectionId, setDeleteCollectionId] = useState(null);
  const [deleteCollectionMockCount, setDeleteCollectionMockCount] = useState(0);
  const [deleteCollectionMoveToCollectionId, setDeleteCollectionMoveToCollectionId] = useState(null);
  const [deleteCollectionMoveToFolderId, setDeleteCollectionMoveToFolderId] = useState(null);
  const [deleteCollectionAlsoDeleteMocks, setDeleteCollectionAlsoDeleteMocks] = useState(false);
  const [deleteCollectionLoading, setDeleteCollectionLoading] = useState(false);
  const [bulkMoveDialog, setBulkMoveDialog] = useState(false);
  const [bulkMoveCollectionId, setBulkMoveCollectionId] = useState(null);
  const [bulkMoveFolderId, setBulkMoveFolderId] = useState(null);
  const [bulkMoveLoading, setBulkMoveLoading] = useState(false);
  const [cloneDialog, setCloneDialog] = useState(false);
  const [cloneMockId, setCloneMockId] = useState(null);
  const [cloneCollectionId, setCloneCollectionId] = useState(null);
  const [cloneFolderId, setCloneFolderId] = useState(null);
  const [cloneLoading, setCloneLoading] = useState(false);
  const [dragOverNodeKey, setDragOverNodeKey] = useState(null);
  const toast = useRef(null);
  const contextMenuRef = useRef(null);
  const draggedMockRef = useRef(null);

  const FOLDER_COLOR_PALETTE = [
    '#6366f1', '#8b5cf6', '#a855f7', '#d946ef', '#ec4899',
    '#f43f5e', '#ef4444', '#f97316', '#eab308', '#84cc16',
    '#22c55e', '#14b8a6', '#06b6d4', '#0ea5e9', '#3b82f6',
    '#64748b', '#78716c', '#000000'
  ];

  useEffect(() => {
    loadCollections();
  }, []);

  useEffect(() => {
    if (collections.length === 0 && treeSelectionData.type === 'all') {
      loadMocksForSelection({ type: 'all' });
      return;
    }
    loadMocksForSelection(treeSelectionData);
  }, [treeSelectionKey, treeSelectionData.type, treeSelectionData.collectionId, treeSelectionData.folderId]);

  const loadCollections = async () => {
    try {
      const data = await collectionService.getAllCollections(true);
      setCollections(data);
    } catch {
      // Silently fail - collections are optional
    }
  };

  const loadMocksForSelection = async (selection) => {
    setLoading(true);
    try {
      let data;
      if (selection.type === 'all' || selection.type === 'uncategorized') {
        data = await mockService.getAllMocks(null, null, null);
      } else if (selection.type === 'collectionAll' || selection.type === 'collectionUncategorized') {
        data = await mockService.getAllMocks(null, selection.collectionId, null);
      } else if (selection.type === 'folder') {
        data = await mockService.getAllMocks(null, null, selection.folderId);
      } else {
        data = await mockService.getAllMocks(null, selection.collectionId ?? null, null);
      }
      setMocks(data);
    } catch (error) {
      toast.current.show({
        severity: 'error',
        summary: 'Error',
        detail: 'Failed to load mocks: ' + error.message,
        life: 3000
      });
    } finally {
      setLoading(false);
    }
  };

  const loadMocks = () => loadMocksForSelection(treeSelectionData);

  const openFolderDialog = (presetCollectionId = null, parentFolderId = null) => {
    setNewFolderCollectionId(presetCollectionId ?? (collections.length ? collections[0].id : null));
    setNewFolderParentId(parentFolderId);
    setNewFolderName('');
    setNewFolderColor('');
    setFolderDialog(true);
  };

  const openEditCollectionDialog = (collectionId) => {
    const c = collections.find((x) => x.id === collectionId);
    if (!c) return;
    setEditCollectionId(c.id);
    setEditCollectionName(c.name);
    setEditCollectionDescription(c.description ?? '');
    setEditCollectionColor(c.color ?? '');
    setEditCollectionDialog(true);
  };

  const saveEditCollection = async () => {
    if (!editCollectionName.trim()) {
      toast.current.show({ severity: 'warn', summary: 'Warning', detail: 'Name is required', life: 3000 });
      return;
    }
    setEditCollectionLoading(true);
    try {
      await collectionService.updateCollection(editCollectionId, {
        name: editCollectionName.trim(),
        description: editCollectionDescription.trim() || null,
        color: editCollectionColor.trim() || null
      });
      toast.current.show({ severity: 'success', summary: 'Success', detail: 'Collection updated', life: 3000 });
      setEditCollectionDialog(false);
      loadCollections();
    } catch (error) {
      toast.current.show({ severity: 'error', summary: 'Error', detail: error.message, life: 3000 });
    } finally {
      setEditCollectionLoading(false);
    }
  };

  const openEditFolderDialog = (folderId, collectionId) => {
    const col = collections.find((c) => c.id === collectionId);
    const folder = col?.folders?.find((f) => f.id === folderId);
    if (!folder) return;
    setEditFolderId(folder.id);
    setEditFolderName(folder.name);
    setEditFolderColor(folder.color ?? '');
    setEditFolderCollectionId(collectionId);
    setEditFolderParentId(folder.parentFolderId ?? null);
    setEditFolderDialog(true);
  };

  const saveEditFolder = async () => {
    if (!editFolderName.trim()) {
      toast.current.show({ severity: 'warn', summary: 'Warning', detail: 'Name is required', life: 3000 });
      return;
    }
    setEditFolderLoading(true);
    try {
      await folderService.updateFolder(editFolderId, {
        name: editFolderName.trim(),
        color: editFolderColor.trim() || null,
        parentFolderId: editFolderParentId
      });
      toast.current.show({ severity: 'success', summary: 'Success', detail: 'Folder updated', life: 3000 });
      setEditFolderDialog(false);
      loadCollections();
    } catch (error) {
      toast.current.show({ severity: 'error', summary: 'Error', detail: error.message, life: 3000 });
    } finally {
      setEditFolderLoading(false);
    }
  };

  const openDeleteFolderDialog = (folderId, collectionId) => {
    const col = collections.find((c) => c.id === collectionId);
    const folder = col?.folders?.find((f) => f.id === folderId);
    const mockCount = folder?.mockCount ?? 0;
    setDeleteFolderId(folderId);
    setDeleteFolderCollectionId(collectionId);
    setDeleteFolderMockCount(mockCount);
    setDeleteFolderMoveToCollectionId(null);
    setDeleteFolderMoveToFolderId(null);
    setDeleteFolderAlsoDeleteMocks(false);
    setDeleteFolderDialog(true);
  };

  const confirmDeleteFolder = async () => {
    if (!deleteFolderId) return;
    setDeleteFolderLoading(true);
    try {
      if (deleteFolderMockCount > 0 && !deleteFolderAlsoDeleteMocks) {
        const mockIds = mocks.filter((m) => m.folderId === deleteFolderId).map((m) => m.id);
        if (mockIds.length > 0) {
          await mockService.bulkUpdateMocks(mockIds, deleteFolderMoveToCollectionId ?? null, deleteFolderMoveToFolderId ?? null);
        }
      }
      await folderService.deleteFolder(deleteFolderId, deleteFolderAlsoDeleteMocks);
      toast.current.show({ severity: 'success', summary: 'Success', detail: 'Folder deleted', life: 3000 });
      setDeleteFolderDialog(false);
      loadCollections();
      loadMocks();
    } catch (error) {
      toast.current.show({ severity: 'error', summary: 'Error', detail: error.message, life: 3000 });
    } finally {
      setDeleteFolderLoading(false);
    }
  };

  const openDeleteCollectionDialog = (collectionId) => {
    const col = collections.find((c) => c.id === collectionId);
    const mockCount = col?.mockCount ?? 0;
    setDeleteCollectionId(collectionId);
    setDeleteCollectionMockCount(mockCount);
    setDeleteCollectionMoveToCollectionId(collections.filter((c) => c.id !== collectionId)[0]?.id ?? null);
    setDeleteCollectionMoveToFolderId(null);
    setDeleteCollectionAlsoDeleteMocks(false);
    setDeleteCollectionDialog(true);
  };

  const confirmDeleteCollection = async () => {
    if (!deleteCollectionId) return;
    setDeleteCollectionLoading(true);
    try {
      if (deleteCollectionMockCount > 0 && !deleteCollectionAlsoDeleteMocks) {
        const mockIds = mocks.filter((m) => m.collectionId === deleteCollectionId).map((m) => m.id);
        if (mockIds.length > 0) {
          await mockService.bulkUpdateMocks(mockIds, deleteCollectionMoveToCollectionId ?? null, deleteCollectionMoveToFolderId ?? null);
        }
      }
      await collectionService.deleteCollection(deleteCollectionId, deleteCollectionAlsoDeleteMocks);
      toast.current.show({ severity: 'success', summary: 'Success', detail: 'Collection deleted', life: 3000 });
      setDeleteCollectionDialog(false);
      loadCollections();
      loadMocks();
    } catch (error) {
      toast.current.show({ severity: 'error', summary: 'Error', detail: error.message, life: 3000 });
    } finally {
      setDeleteCollectionLoading(false);
    }
  };

  const openBulkMoveDialog = () => {
    setBulkMoveCollectionId(null);
    setBulkMoveFolderId(null);
    setBulkMoveDialog(true);
  };

  const saveBulkMove = async () => {
    if (!selectedMocks?.length) return;
    setBulkMoveLoading(true);
    try {
      await mockService.bulkUpdateMocks(
        selectedMocks.map((m) => m.id),
        bulkMoveCollectionId,
        bulkMoveFolderId
      );
      toast.current.show({ severity: 'success', summary: 'Success', detail: `${selectedMocks.length} route(s) updated`, life: 3000 });
      setBulkMoveDialog(false);
      setSelectedMocks(null);
      loadMocks();
      loadCollections();
    } catch (error) {
      toast.current.show({ severity: 'error', summary: 'Error', detail: error.message, life: 3000 });
    } finally {
      setBulkMoveLoading(false);
    }
  };

  const exportCollectionById = async (collectionId) => {
    const col = collections.find((c) => c.id === collectionId);
    if (!col) return;
    try {
      const data = await collectionService.exportCollection(col.id);
      const json = JSON.stringify(data, null, 2);
      const blob = new Blob([json], { type: 'application/json' });
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `${col.name.toLowerCase().replace(/\s+/g, '-')}-collection.json`;
      document.body.appendChild(a);
      a.click();
      document.body.removeChild(a);
      URL.revokeObjectURL(url);
      toast.current.show({ severity: 'success', summary: 'Success', detail: 'Collection exported successfully', life: 3000 });
    } catch (error) {
      toast.current.show({ severity: 'error', summary: 'Error', detail: 'Failed to export: ' + error.message, life: 3000 });
    }
  };

  const importCollectionFromJson = async () => {
    if (!importCollectionJson.trim()) {
      toast.current.show({ severity: 'warn', summary: 'Warning', detail: 'Please paste collection JSON or upload a file', life: 3000 });
      return;
    }
    setImportCollectionLoading(true);
    try {
      const data = JSON.parse(importCollectionJson);
      const result = await collectionService.importCollection(data);
      toast.current.show({ severity: 'success', summary: 'Success', detail: result.message, life: 4000 });
      setImportCollectionDialog(false);
      setImportCollectionJson('');
      loadCollections();
      loadMocks();
    } catch (error) {
      toast.current.show({ severity: 'error', summary: 'Error', detail: error.message, life: 5000 });
    } finally {
      setImportCollectionLoading(false);
    }
  };

  const onCollectionFileUpload = (e) => {
    const file = e.files && e.files[0];
    if (!file) return;
    const reader = new FileReader();
    reader.onload = (event) => {
      try {
        const text = event.target.result;
        JSON.parse(text);
        setImportCollectionJson(text);
        toast.current.show({ severity: 'info', summary: 'File Loaded', detail: `"${file.name}" loaded. Click Import to proceed.`, life: 3000 });
      } catch {
        toast.current.show({ severity: 'error', summary: 'Invalid JSON', detail: 'The uploaded file does not contain valid JSON.', life: 4000 });
      }
    };
    reader.readAsText(file);
    e.options.clear();
  };

  const saveNewCollection = async () => {
    if (!newCollectionName.trim()) {
      toast.current.show({ severity: 'warn', summary: 'Warning', detail: 'Name is required', life: 3000 });
      return;
    }
    setNewCollectionLoading(true);
    try {
      await collectionService.createCollection({
        name: newCollectionName.trim(),
        description: newCollectionDescription.trim() || null,
        color: newCollectionColor.trim() || null
      });
      toast.current.show({ severity: 'success', summary: 'Success', detail: 'Collection created', life: 3000 });
      setNewCollectionDialog(false);
      setNewCollectionName('');
      setNewCollectionDescription('');
      setNewCollectionColor('');
      loadCollections();
    } catch (error) {
      toast.current.show({ severity: 'error', summary: 'Error', detail: error.message, life: 3000 });
    } finally {
      setNewCollectionLoading(false);
    }
  };

  const saveFolder = async () => {
    if (!newFolderName.trim() || !newFolderCollectionId) {
      toast.current.show({ severity: 'warn', summary: 'Warning', detail: 'Select a collection and enter folder name', life: 3000 });
      return;
    }
    setFolderDialogLoading(true);
    try {
      const folderData = { name: newFolderName.trim(), color: newFolderColor.trim() || null };
      if (newFolderParentId) folderData.parentFolderId = newFolderParentId;
      await folderService.createFolder(newFolderCollectionId, folderData);
      toast.current.show({ severity: 'success', summary: 'Success', detail: 'Folder created', life: 3000 });
      setFolderDialog(false);
      loadCollections();
    } catch (error) {
      toast.current.show({ severity: 'error', summary: 'Error', detail: error.message, life: 3000 });
    } finally {
      setFolderDialogLoading(false);
    }
  };

  function findNodeByKey(nodes, key) {
    if (!nodes || !key) return null;
    for (const node of nodes) {
      if (node.key === key) return node.data ? { ...node.data, key: node.key } : { key: node.key };
      if (node.children) {
        const found = findNodeByKey(node.children, key);
        if (found) return found;
      }
    }
    return null;
  }

  const treeNodes = useMemo(() => {
    const nodes = [
      { key: 'all', label: 'All', data: { type: 'all' }, icon: 'pi pi-fw pi-th-large' },
      { key: 'uncategorized', label: 'Uncategorized', data: { type: 'uncategorized' }, icon: 'pi pi-fw pi-folder-open' }
    ];
    (collections || []).forEach((c) => {
      const folderList = c.folders || [];
      const children = [
        { key: `collection-${c.id}-all`, label: 'All', data: { type: 'collectionAll', collectionId: c.id }, icon: 'pi pi-fw pi-list' },
        { key: `collection-${c.id}-uncategorized`, label: 'Uncategorized', data: { type: 'collectionUncategorized', collectionId: c.id }, icon: 'pi pi-fw pi-folder-open' }
      ];
      folderList.forEach((f) => {
        children.push({
          key: `folder-${f.id}`,
          label: f.mockCount != null ? `${f.name} (${f.mockCount})` : f.name,
          data: { type: 'folder', folderId: f.id, collectionId: c.id, color: f.color },
          icon: 'pi pi-fw pi-folder'
        });
      });
      nodes.push({
        key: `collection-${c.id}`,
        label: c.mockCount != null ? `${c.name} (${c.mockCount})` : c.name,
        data: { type: 'collection', collectionId: c.id, color: c.color },
        icon: 'pi pi-fw pi-folder',
        children
      });
    });
    return nodes;
  }, [collections]);

  const onTreeSelectionChange = (e) => {
    const key = e.value && (typeof e.value === 'string' ? e.value : Object.keys(e.value || {})[0]);
    if (!key) return;
    const data = findNodeByKey(treeNodes, key);
    setTreeSelectionKey(key);
    setTreeSelectionData(data || { type: 'all' });
  };

  const contextMenuNodeData = useMemo(
    () => (contextMenuNodeKey ? findNodeByKey(treeNodes, contextMenuNodeKey) : null),
    [treeNodes, contextMenuNodeKey]
  );

  const contextMenuModel = useMemo(() => {
    if (!contextMenuNodeData) return [];
    const { type, collectionId, folderId } = contextMenuNodeData;
    const items = [];
    if (type === 'collection' && collectionId) {
      items.push({ label: 'Edit collection', icon: 'pi pi-pencil', command: () => openEditCollectionDialog(collectionId) });
      items.push({ label: 'New folder', icon: 'pi pi-folder-plus', command: () => openFolderDialog(collectionId) });
      items.push({ label: 'Data Buckets', icon: 'pi pi-database', command: () => navigate(`/data-buckets/${collectionId}`) });
      items.push({ separator: true });
      items.push({ label: 'Export collection', icon: 'pi pi-download', command: () => exportCollectionById(collectionId) });
      items.push({ separator: true });
      items.push({ label: 'Delete collection', icon: 'pi pi-trash', className: 'text-red-500', command: () => openDeleteCollectionDialog(collectionId) });
    }
    if ((type === 'collectionAll' || type === 'collectionUncategorized') && collectionId) {
      items.push({ label: 'New folder', icon: 'pi pi-folder-plus', command: () => openFolderDialog(collectionId) });
    }
    if (type === 'folder' && folderId && collectionId) {
      items.push({ label: 'New mock here', icon: 'pi pi-plus', command: () => openNewMockInFolder(collectionId, folderId) });
      items.push({ label: 'New subfolder', icon: 'pi pi-folder-plus', command: () => openFolderDialog(collectionId, folderId) });
      items.push({ separator: true });
      items.push({ label: 'Edit folder', icon: 'pi pi-pencil', command: () => openEditFolderDialog(folderId, collectionId) });
      items.push({ label: 'Delete folder', icon: 'pi pi-trash', className: 'text-red-500', command: () => openDeleteFolderDialog(folderId, collectionId) });
    }
    return items;
  }, [contextMenuNodeData]);

  const onTreeContextMenu = (e) => {
    setContextMenuNodeKey(e.node?.key ?? null);
    if (e.originalEvent && contextMenuRef.current) contextMenuRef.current.show(e.originalEvent);
  };

  const filteredMocks = useMemo(() => {
    if (treeSelectionData.type === 'uncategorized') return mocks.filter((m) => !m.collectionId);
    if (treeSelectionData.type === 'collectionUncategorized') return mocks.filter((m) => m.collectionId === treeSelectionData.collectionId && !m.folderId);
    return mocks;
  }, [mocks, treeSelectionData.type, treeSelectionData.collectionId]);

  const showCollectionColumn = treeSelectionData.type === 'all' || treeSelectionData.type === 'uncategorized';

  const openNew = () => {
    setMock(emptyMock());
    setIsEditMode(false);
    setTemplateVariablesModalVisible(false);
    setMockDialog(true);
  };

  const openNewMockInFolder = (collectionId, folderId) => {
    setMock({ ...emptyMock(), collectionId, folderId });
    setIsEditMode(false);
    setTemplateVariablesModalVisible(false);
    setMockDialog(true);
  };

  const hideDialog = () => {
    setMockDialog(false);
  };

  /** Receives the API payload (responses[] already assembled) from MockDialog. */
  const saveMock = async (apiMock) => {
    try {
      if (isEditMode) {
        await mockService.updateMock(mock.id, apiMock);
        toast.current.show({ severity: 'success', summary: 'Success', detail: 'Mock updated successfully', life: 3000 });
      } else {
        await mockService.createMock(apiMock);
        toast.current.show({ severity: 'success', summary: 'Success', detail: 'Mock created successfully', life: 3000 });
      }

      setMockDialog(false);
      setMock(null);
      loadMocks();
      loadCollections();
    } catch (error) {
      toast.current.show({
        severity: 'error',
        summary: 'Error',
        detail: 'Failed to save mock: ' + error.message,
        life: 3000
      });
    }
  };

  const editMock = async (mockRow) => {
    try {
      const fullMock = await mockService.getMock(mockRow.id);
      setMock(fromApiMock(fullMock));
      setIsEditMode(true);
      setTemplateVariablesModalVisible(false);
      setMockDialog(true);
    } catch (error) {
      toast.current.show({
        severity: 'error',
        summary: 'Error',
        detail: 'Failed to load mock details: ' + error.message,
        life: 3000
      });
    }
  };

  const deleteMock = (mock) => {
    confirmDialog({
      message: `Are you sure you want to delete this mock response?`,
      header: 'Delete Confirmation',
      icon: 'pi pi-exclamation-triangle',
      acceptClassName: 'p-button-danger',
      accept: async () => {
        try {
          await mockService.deleteMock(mock.id);
          toast.current.show({
            severity: 'success',
            summary: 'Success',
            detail: 'Mock deleted successfully',
            life: 3000
          });
          loadMocks();
          loadCollections();
        } catch (error) {
          toast.current.show({
            severity: 'error',
            summary: 'Error',
            detail: 'Failed to delete mock: ' + error.message,
            life: 3000
          });
        }
      }
    });
  };

  const toggleMock = async (mock) => {
    try {
      await mockService.toggleMock(mock.id);
      toast.current.show({
        severity: 'success',
        summary: 'Success',
        detail: `Mock ${mock.isActive ? 'deactivated' : 'activated'} successfully`,
        life: 3000
      });
      loadMocks();
      loadCollections();
    } catch (error) {
      toast.current.show({
        severity: 'error',
        summary: 'Error',
        detail: 'Failed to toggle mock: ' + error.message,
        life: 3000
      });
    }
  };

  const resetSequence = async (mockRow) => {
    try {
      await mockService.resetSequence(mockRow.id);
      toast.current.show({
        severity: 'success',
        summary: 'Success',
        detail: 'Sequence counter reset',
        life: 3000
      });
    } catch (error) {
      toast.current.show({
        severity: 'error',
        summary: 'Error',
        detail: 'Failed to reset sequence: ' + error.message,
        life: 3000
      });
    }
  };

  const duplicateMock = async (mockRow) => {
    try {
      await mockService.duplicateMock(mockRow.id);
      toast.current.show({
        severity: 'success',
        summary: 'Success',
        detail: 'Mock duplicated successfully',
        life: 3000
      });
      loadMocks();
      loadCollections();
    } catch (error) {
      toast.current.show({
        severity: 'error',
        summary: 'Error',
        detail: 'Failed to duplicate mock: ' + error.message,
        life: 3000
      });
    }
  };

  const openCloneDialog = (mockRow) => {
    setCloneMockId(mockRow.id);
    setCloneCollectionId(null);
    setCloneFolderId(null);
    setCloneDialog(true);
  };

  const saveClone = async () => {
    if (!cloneMockId) return;
    setCloneLoading(true);
    try {
      await mockService.duplicateMock(cloneMockId, cloneCollectionId, cloneFolderId);
      toast.current.show({
        severity: 'success',
        summary: 'Success',
        detail: 'Mock cloned to collection successfully',
        life: 3000
      });
      setCloneDialog(false);
      loadMocks();
      loadCollections();
    } catch (error) {
      toast.current.show({
        severity: 'error',
        summary: 'Error',
        detail: 'Failed to clone mock: ' + error.message,
        life: 3000
      });
    } finally {
      setCloneLoading(false);
    }
  };

  const onMockDragStart = (e, mockRow) => {
    draggedMockRef.current = mockRow;
    e.dataTransfer.effectAllowed = 'move';
    e.dataTransfer.setData('text/plain', mockRow.id.toString());
  };

  const onTreeNodeDragOver = (e, nodeKey) => {
    if (!draggedMockRef.current) return;
    e.preventDefault();
    e.dataTransfer.dropEffect = 'move';
    setDragOverNodeKey(nodeKey);
  };

  const onTreeNodeDragLeave = () => {
    setDragOverNodeKey(null);
  };

  const onTreeNodeDrop = async (e, nodeData) => {
    e.preventDefault();
    setDragOverNodeKey(null);
    const mock = draggedMockRef.current;
    draggedMockRef.current = null;
    if (!mock) return;

    const { type, collectionId, folderId } = nodeData;
    let targetCollectionId = null;
    let targetFolderId = null;

    if (type === 'collection' || type === 'collectionAll' || type === 'collectionUncategorized') {
      targetCollectionId = collectionId;
    } else if (type === 'folder') {
      targetCollectionId = collectionId;
      targetFolderId = folderId;
    } else if (type === 'uncategorized' || type === 'all') {
      targetCollectionId = null;
    } else {
      return;
    }

    if (mock.collectionId === targetCollectionId && mock.folderId === targetFolderId) return;

    try {
      await mockService.bulkUpdateMocks([mock.id], targetCollectionId, targetFolderId);
      toast.current.show({
        severity: 'success',
        summary: 'Moved',
        detail: `Mock moved successfully`,
        life: 2000
      });
      loadMocks();
      loadCollections();
    } catch (error) {
      toast.current.show({
        severity: 'error',
        summary: 'Error',
        detail: 'Failed to move mock: ' + error.message,
        life: 3000
      });
    }
  };

  const dragHandleTemplate = (rowData) => (
    <div
      draggable
      onDragStart={(e) => onMockDragStart(e, rowData)}
      className="cursor-move flex align-items-center justify-content-center"
      style={{ padding: '0.25rem' }}
    >
      <i className="pi pi-bars text-color-secondary" />
    </div>
  );

  const clearAllMocks = () => {
    confirmDialog({
      message: 'Are you sure you want to delete ALL mock responses? This action cannot be undone!',
      header: 'Clear All Confirmation',
      icon: 'pi pi-exclamation-triangle',
      acceptClassName: 'p-button-danger',
      accept: async () => {
        try {
          const result = await mockService.clearAllMocks();
          toast.current.show({
            severity: 'success',
            summary: 'Success',
            detail: result.message,
            life: 3000
          });
          loadMocks();
        } catch (error) {
          toast.current.show({
            severity: 'error',
            summary: 'Error',
            detail: 'Failed to clear mocks: ' + error.message,
            life: 3000
          });
        }
      }
    });
  };

  const importFromCurl = async () => {
    if (!curlCommand.trim()) {
      toast.current.show({ severity: 'warn', summary: 'Warning', detail: 'Please enter a cURL command', life: 3000 });
      return;
    }
    setCurlLoading(true);
    try {
      const result = await mockService.importCurl(curlCommand);
      toast.current.show({
        severity: 'success',
        summary: 'Success',
        detail: `Mock imported: ${result.httpMethod} ${result.route} (${getDefaultResponse(result)?.statusCode ?? "-"})`,
        life: 4000
      });
      setCurlDialog(false);
      setCurlCommand('');
      loadMocks();
    } catch (error) {
      toast.current.show({ severity: 'error', summary: 'Error', detail: error.message, life: 5000 });
    } finally {
      setCurlLoading(false);
    }
  };

  const importFromOpenApi = async () => {
    if (!openApiJson.trim()) {
      toast.current.show({ severity: 'warn', summary: 'Warning', detail: 'Please enter OpenAPI JSON', life: 3000 });
      return;
    }
    setOpenApiLoading(true);
    try {
      const result = await mockService.importOpenApi(openApiJson);
      toast.current.show({
        severity: 'success',
        summary: 'Success',
        detail: result.message,
        life: 4000
      });
      setOpenApiDialog(false);
      setOpenApiJson('');
      loadMocks();
    } catch (error) {
      toast.current.show({ severity: 'error', summary: 'Error', detail: error.message, life: 5000 });
    } finally {
      setOpenApiLoading(false);
    }
  };

  // ========== Column Templates ==========
  const statusBodyTemplate = (rowData) => (
    <Tag
      value={rowData.isActive ? 'Active' : 'Inactive'}
      severity={rowData.isActive ? 'success' : 'danger'}
    />
  );

  const httpMethodBodyTemplate = (rowData) => {
    const methodColors = {
      GET: 'info', POST: 'success', PUT: 'warning', DELETE: 'danger',
      PATCH: 'help', HEAD: 'secondary', OPTIONS: 'secondary'
    };
    return <Tag value={rowData.httpMethod} severity={methodColors[rowData.httpMethod] || 'info'} rounded />;
  };

  const statusCodeBodyTemplate = (rowData) => {
    const getSeverity = (code) => {
      if (code >= 200 && code < 300) return 'success';
      if (code >= 300 && code < 400) return 'info';
      if (code >= 400 && code < 500) return 'warning';
      if (code >= 500) return 'danger';
      return 'secondary';
    };
    const statusCode = getDefaultResponse(rowData)?.statusCode;
    return statusCode ? <Tag value={statusCode} severity={getSeverity(statusCode)} /> : <span className="text-color-secondary">-</span>;
  };

  const featuresBodyTemplate = (rowData) => {
    const features = [];
    const conditionals = countResponses(rowData, RESPONSE_KIND.Conditional);
    const steps = countResponses(rowData, RESPONSE_KIND.Step);
    if (conditionals > 0) {
      features.push(
        <Tag key="rules" value={`${conditionals} Conditional`} severity="info" icon="pi pi-sitemap" className="mr-1" />
      );
    }
    if (rowData.isSequential && steps > 0) {
      features.push(
        <Tag key="seq" value={`${steps} Steps`} severity="help" icon="pi pi-replay" className="mr-1" />
      );
    }
    return features.length > 0 ? <div className="flex flex-wrap gap-1">{features}</div> : <span className="text-color-secondary">-</span>;
  };

  const actionBodyTemplate = (rowData) => (
    <div className="flex gap-1">
      <Button
        icon={rowData.isActive ? 'pi pi-eye-slash' : 'pi pi-eye'}
        rounded text
        severity={rowData.isActive ? 'warning' : 'success'}
        className="p-button-sm"
        onClick={() => toggleMock(rowData)}
        tooltip={rowData.isActive ? 'Deactivate' : 'Activate'}
        tooltipOptions={{ position: 'top' }}
      />
      <Button
        icon="pi pi-pencil"
        rounded text
        className="p-button-sm"
        onClick={() => editMock(rowData)}
        tooltip="Edit"
        tooltipOptions={{ position: 'top' }}
      />
      <Button
        icon="pi pi-copy"
        rounded text
        severity="info"
        className="p-button-sm"
        onClick={() => duplicateMock(rowData)}
        tooltip="Duplicate"
        tooltipOptions={{ position: 'top' }}
      />
      <Button
        icon="pi pi-clone"
        rounded text
        severity="help"
        className="p-button-sm"
        onClick={() => openCloneDialog(rowData)}
        tooltip="Clone to collection"
        tooltipOptions={{ position: 'top' }}
      />
      {rowData.isSequential && countResponses(rowData, RESPONSE_KIND.Step) > 0 && (
        <Button
          icon="pi pi-replay"
          rounded text
          severity="help"
          className="p-button-sm"
          onClick={() => resetSequence(rowData)}
          tooltip="Reset Sequence"
          tooltipOptions={{ position: 'top' }}
        />
      )}
      <Button
        icon="pi pi-trash"
        rounded text
        severity="danger"
        className="p-button-sm"
        onClick={() => deleteMock(rowData)}
        tooltip="Delete"
        tooltipOptions={{ position: 'top' }}
      />
    </div>
  );

  const leftToolbarTemplate = () => (
    <div className="flex flex-wrap gap-2">
      <Button label="New Mock" icon="pi pi-plus" severity="success" onClick={openNew} />
      {selectedMocks?.length > 0 && (
        <Button label={`Move to collection (${selectedMocks.length})`} icon="pi pi-folder-open" severity="secondary" outlined onClick={openBulkMoveDialog} />
      )}
      <Button label="Import cURL" icon="pi pi-download" severity="help" outlined onClick={() => setCurlDialog(true)} className="hidden-label-sm" />
      <Button label="Import OpenAPI" icon="pi pi-file-import" severity="info" outlined onClick={() => setOpenApiDialog(true)} className="hidden-label-sm" />
    </div>
  );

  const rightToolbarTemplate = () => (
    <div className="flex flex-wrap gap-2 align-items-center">
      <Button icon="pi pi-refresh" outlined onClick={loadMocks} tooltip="Refresh" tooltipOptions={{ position: 'top' }} />
      <Button icon="pi pi-trash" severity="danger" outlined onClick={clearAllMocks} tooltip="Clear All" tooltipOptions={{ position: 'top' }} />
    </div>
  );

  const header = (
    <div className="flex flex-wrap gap-2 align-items-center justify-content-between">
      <h4 className="m-0">Manage Mock Responses</h4>
      <IconField iconPosition="left">
        <InputIcon className="pi pi-search" />
        <InputText type="search" onInput={(e) => setGlobalFilter(e.target.value)} placeholder="Search..." />
      </IconField>
    </div>
  );

  return (
    <div>
      <Toast ref={toast} />
      <ConfirmDialog />

      <Dialog
        visible={folderDialog}
        header={newFolderParentId ? 'New Subfolder' : 'New Folder'}
        modal
        className="p-fluid"
        style={{ width: '22rem' }}
        onHide={() => setFolderDialog(false)}
        footer={
          <>
            <Button label="Cancel" icon="pi pi-times" outlined onClick={() => setFolderDialog(false)} />
            <Button label="Create" icon="pi pi-check" loading={folderDialogLoading} onClick={saveFolder} />
          </>
        }
      >
        <div className="field">
          <label htmlFor="newFolderCollection">Collection</label>
          <Dropdown
            id="newFolderCollection"
            value={newFolderCollectionId}
            options={collections.map(c => ({ label: c.name, value: c.id }))}
            onChange={(e) => setNewFolderCollectionId(e.value)}
            placeholder="Select collection"
            className="w-full"
            disabled={!!newFolderParentId}
          />
        </div>
        <div className="field">
          <label htmlFor="newFolderName">Folder name</label>
          <InputText
            id="newFolderName"
            value={newFolderName}
            onChange={(e) => setNewFolderName(e.target.value)}
            placeholder="e.g. Auth, Users"
            className="w-full"
          />
        </div>
        <div className="field">
          <label>Color</label>
          <div className="flex flex-wrap gap-2 align-items-center mt-1">
            <button
              type="button"
              className="border-circle w-2rem h-2rem border-2 surface-border flex-shrink-0"
              style={{ backgroundColor: 'transparent' }}
              onClick={() => setNewFolderColor('')}
              title="No color"
            />
            {FOLDER_COLOR_PALETTE.map((hex) => (
              <button
                key={hex}
                type="button"
                className="border-circle w-2rem h-2rem border-2 flex-shrink-0"
                style={{
                  backgroundColor: hex,
                  borderColor: newFolderColor === hex ? 'var(--primary-color)' : 'var(--surface-border)'
                }}
                onClick={() => setNewFolderColor(hex)}
                title={hex}
              />
            ))}
          </div>
        </div>
      </Dialog>

      <Dialog
        visible={editCollectionDialog}
        header="Edit Collection"
        modal
        className="p-fluid"
        style={{ width: '22rem' }}
        onHide={() => setEditCollectionDialog(false)}
        footer={
          <>
            <Button label="Cancel" icon="pi pi-times" outlined onClick={() => setEditCollectionDialog(false)} />
            <Button label="Save" icon="pi pi-check" loading={editCollectionLoading} onClick={saveEditCollection} />
          </>
        }
      >
        <div className="field">
          <label htmlFor="editCollectionName">Name</label>
          <InputText
            id="editCollectionName"
            value={editCollectionName}
            onChange={(e) => setEditCollectionName(e.target.value)}
            className="w-full"
          />
        </div>
        <div className="field">
          <label htmlFor="editCollectionDescription">Description</label>
          <InputTextarea
            id="editCollectionDescription"
            value={editCollectionDescription}
            onChange={(e) => setEditCollectionDescription(e.target.value)}
            rows={2}
            className="w-full"
          />
        </div>
        <div className="field">
          <label>Color</label>
          <div className="flex flex-wrap gap-2 align-items-center mt-1">
            <button
              type="button"
              className="border-circle w-2rem h-2rem border-2 surface-border flex-shrink-0"
              style={{ backgroundColor: 'transparent' }}
              onClick={() => setEditCollectionColor('')}
              title="No color"
            />
            {FOLDER_COLOR_PALETTE.map((hex) => (
              <button
                key={hex}
                type="button"
                className="border-circle w-2rem h-2rem border-2 flex-shrink-0"
                style={{
                  backgroundColor: hex,
                  borderColor: editCollectionColor === hex ? 'var(--primary-color)' : 'var(--surface-border)'
                }}
                onClick={() => setEditCollectionColor(hex)}
                title={hex}
              />
            ))}
          </div>
        </div>
      </Dialog>

      <Dialog
        visible={editFolderDialog}
        header="Edit Folder"
        modal
        className="p-fluid"
        style={{ width: '22rem' }}
        onHide={() => setEditFolderDialog(false)}
        footer={
          <>
            <Button label="Cancel" icon="pi pi-times" outlined onClick={() => setEditFolderDialog(false)} />
            <Button label="Save" icon="pi pi-check" loading={editFolderLoading} onClick={saveEditFolder} />
          </>
        }
      >
        <div className="field">
          <label htmlFor="editFolderName">Folder name</label>
          <InputText
            id="editFolderName"
            value={editFolderName}
            onChange={(e) => setEditFolderName(e.target.value)}
            className="w-full"
          />
        </div>
        <div className="field">
          <label htmlFor="editFolderParentId">Parent folder</label>
          <Dropdown
            id="editFolderParentId"
            value={editFolderParentId}
            options={[
              { label: 'None (root)', value: null },
              ...(collections.find((c) => c.id === editFolderCollectionId)?.folders || [])
                .filter((f) => f.id !== editFolderId)
                .map((f) => ({ label: f.name, value: f.id }))
            ]}
            onChange={(e) => setEditFolderParentId(e.value)}
            placeholder="None"
            className="w-full"
          />
        </div>
        <div className="field">
          <label>Color</label>
          <div className="flex flex-wrap gap-2 align-items-center mt-1">
            <button
              type="button"
              className="border-circle w-2rem h-2rem border-2 surface-border flex-shrink-0"
              style={{ backgroundColor: 'transparent' }}
              onClick={() => setEditFolderColor('')}
              title="No color"
            />
            {FOLDER_COLOR_PALETTE.map((hex) => (
              <button
                key={hex}
                type="button"
                className="border-circle w-2rem h-2rem border-2 flex-shrink-0"
                style={{
                  backgroundColor: hex,
                  borderColor: editFolderColor === hex ? 'var(--primary-color)' : 'var(--surface-border)'
                }}
                onClick={() => setEditFolderColor(hex)}
                title={hex}
              />
            ))}
          </div>
        </div>
      </Dialog>

      <Dialog
        visible={newCollectionDialog}
        header="New Collection"
        modal
        className="p-fluid"
        style={{ width: '22rem' }}
        onHide={() => setNewCollectionDialog(false)}
        footer={
          <>
            <Button label="Cancel" icon="pi pi-times" outlined onClick={() => setNewCollectionDialog(false)} />
            <Button label="Create" icon="pi pi-check" loading={newCollectionLoading} onClick={saveNewCollection} />
          </>
        }
      >
        <div className="field">
          <label htmlFor="newCollectionName">Name</label>
          <InputText
            id="newCollectionName"
            value={newCollectionName}
            onChange={(e) => setNewCollectionName(e.target.value)}
            placeholder="Collection name"
            className="w-full"
          />
        </div>
        <div className="field">
          <label htmlFor="newCollectionDescription">Description</label>
          <InputTextarea
            id="newCollectionDescription"
            value={newCollectionDescription}
            onChange={(e) => setNewCollectionDescription(e.target.value)}
            rows={2}
            className="w-full"
          />
        </div>
        <div className="field">
          <label>Color</label>
          <div className="flex flex-wrap gap-2 align-items-center mt-1">
            <button
              type="button"
              className="border-circle w-2rem h-2rem border-2 surface-border flex-shrink-0"
              style={{ backgroundColor: 'transparent' }}
              onClick={() => setNewCollectionColor('')}
              title="No color"
            />
            {FOLDER_COLOR_PALETTE.map((hex) => (
              <button
                key={hex}
                type="button"
                className="border-circle w-2rem h-2rem border-2 flex-shrink-0"
                style={{
                  backgroundColor: hex,
                  borderColor: newCollectionColor === hex ? 'var(--primary-color)' : 'var(--surface-border)'
                }}
                onClick={() => setNewCollectionColor(hex)}
                title={hex}
              />
            ))}
          </div>
        </div>
      </Dialog>

      <Dialog
        visible={deleteFolderDialog}
        header="Delete Folder"
        modal
        className="p-fluid"
        style={{ width: '28rem' }}
        onHide={() => setDeleteFolderDialog(false)}
        footer={
          <>
            <Button label="Cancel" icon="pi pi-times" outlined onClick={() => setDeleteFolderDialog(false)} />
            <Button label="Delete" icon="pi pi-trash" severity="danger" loading={deleteFolderLoading} onClick={confirmDeleteFolder} />
          </>
        }
      >
        {deleteFolderMockCount > 0 ? (
          <>
            <p className="mb-3">This folder has <strong>{deleteFolderMockCount}</strong> route(s).</p>
            <div className="field mb-3">
              <label>Move routes to</label>
              <div className="grid">
                <div className="col-12 md:col-6">
                  <Dropdown
                    value={deleteFolderMoveToCollectionId}
                    options={[
                      { label: 'Uncategorized', value: null },
                      ...collections.filter((c) => c.id !== deleteFolderCollectionId).map((c) => ({ label: c.name, value: c.id }))
                    ]}
                    onChange={(e) => { setDeleteFolderMoveToCollectionId(e.value); setDeleteFolderMoveToFolderId(null); }}
                    placeholder="Collection"
                    className="w-full"
                  />
                </div>
                <div className="col-12 md:col-6">
                  <Dropdown
                    value={deleteFolderMoveToFolderId}
                    options={[
                      { label: 'Uncategorized', value: null },
                      ...(collections.find((c) => c.id === deleteFolderMoveToCollectionId)?.folders || []).map((f) => ({ label: f.name, value: f.id }))
                    ]}
                    onChange={(e) => setDeleteFolderMoveToFolderId(e.value)}
                    placeholder="Folder"
                    className="w-full"
                    disabled={!deleteFolderMoveToCollectionId}
                  />
                </div>
              </div>
            </div>
            <div className="field-checkbox mb-0">
              <Checkbox
                inputId="deleteFolderAlsoDeleteMocks"
                checked={deleteFolderAlsoDeleteMocks}
                onChange={(e) => setDeleteFolderAlsoDeleteMocks(e.checked)}
              />
              <label htmlFor="deleteFolderAlsoDeleteMocks">Delete routes instead</label>
            </div>
          </>
        ) : (
          <p>Delete this folder? Child folders will become root folders.</p>
        )}
      </Dialog>

      <Dialog
        visible={deleteCollectionDialog}
        header="Delete Collection"
        modal
        className="p-fluid"
        style={{ width: '28rem' }}
        onHide={() => setDeleteCollectionDialog(false)}
        footer={
          <>
            <Button label="Cancel" icon="pi pi-times" outlined onClick={() => setDeleteCollectionDialog(false)} />
            <Button label="Delete" icon="pi pi-trash" severity="danger" loading={deleteCollectionLoading} onClick={confirmDeleteCollection} />
          </>
        }
      >
        {deleteCollectionMockCount > 0 ? (
          <>
            <p className="mb-3">This collection has <strong>{deleteCollectionMockCount}</strong> route(s).</p>
            <div className="field mb-3">
              <label>Move routes to</label>
              <div className="grid">
                <div className="col-12 md:col-6">
                  <Dropdown
                    value={deleteCollectionMoveToCollectionId}
                    options={[
                      { label: 'Uncategorized', value: null },
                      ...collections.filter((c) => c.id !== deleteCollectionId).map((c) => ({ label: c.name, value: c.id }))
                    ]}
                    onChange={(e) => { setDeleteCollectionMoveToCollectionId(e.value); setDeleteCollectionMoveToFolderId(null); }}
                    placeholder="Collection"
                    className="w-full"
                  />
                </div>
                <div className="col-12 md:col-6">
                  <Dropdown
                    value={deleteCollectionMoveToFolderId}
                    options={[
                      { label: 'Uncategorized', value: null },
                      ...(collections.find((c) => c.id === deleteCollectionMoveToCollectionId)?.folders || []).map((f) => ({ label: f.name, value: f.id }))
                    ]}
                    onChange={(e) => setDeleteCollectionMoveToFolderId(e.value)}
                    placeholder="Folder"
                    className="w-full"
                    disabled={!deleteCollectionMoveToCollectionId}
                  />
                </div>
              </div>
            </div>
            <div className="field-checkbox mb-0">
              <Checkbox
                inputId="deleteCollectionAlsoDeleteMocks"
                checked={deleteCollectionAlsoDeleteMocks}
                onChange={(e) => setDeleteCollectionAlsoDeleteMocks(e.checked)}
              />
              <label htmlFor="deleteCollectionAlsoDeleteMocks">Delete routes instead</label>
            </div>
          </>
        ) : (
          <p>Delete this collection?</p>
        )}
      </Dialog>

      <Dialog
        visible={bulkMoveDialog}
        header={`Move ${selectedMocks?.length ?? 0} route(s) to collection`}
        modal
        className="p-fluid"
        style={{ width: '22rem' }}
        onHide={() => setBulkMoveDialog(false)}
        footer={
          <>
            <Button label="Cancel" icon="pi pi-times" outlined onClick={() => setBulkMoveDialog(false)} />
            <Button label="Update" icon="pi pi-check" loading={bulkMoveLoading} onClick={saveBulkMove} />
          </>
        }
      >
        <div className="field">
          <label>Collection</label>
          <Dropdown
            value={bulkMoveCollectionId}
            options={collections.map((c) => ({ label: c.name, value: c.id }))}
            onChange={(e) => { setBulkMoveCollectionId(e.value); setBulkMoveFolderId(null); }}
            placeholder="Select collection (or leave uncategorized)"
            className="w-full"
            showClear
          />
        </div>
        <div className="field">
          <label>Folder</label>
          <Dropdown
            value={bulkMoveFolderId}
            options={[
              { label: 'Uncategorized', value: null },
              ...(collections.find((c) => c.id === bulkMoveCollectionId)?.folders || []).map((f) => ({ label: f.name, value: f.id }))
            ]}
            onChange={(e) => setBulkMoveFolderId(e.value)}
            placeholder="Uncategorized"
            className="w-full"
            disabled={!bulkMoveCollectionId}
            showClear
          />
        </div>
      </Dialog>

      <Dialog
        visible={cloneDialog}
        header="Clone Mock to Collection"
        modal
        className="p-fluid"
        style={{ width: '22rem' }}
        onHide={() => setCloneDialog(false)}
        footer={
          <>
            <Button label="Cancel" icon="pi pi-times" outlined onClick={() => setCloneDialog(false)} />
            <Button label="Clone" icon="pi pi-clone" loading={cloneLoading} onClick={saveClone} />
          </>
        }
      >
        <div className="field">
          <label>Target Collection</label>
          <Dropdown
            value={cloneCollectionId}
            options={collections.map((c) => ({ label: c.name, value: c.id }))}
            onChange={(e) => { setCloneCollectionId(e.value); setCloneFolderId(null); }}
            placeholder="Select collection (or leave uncategorized)"
            className="w-full"
            showClear
          />
        </div>
        <div className="field">
          <label>Target Folder</label>
          <Dropdown
            value={cloneFolderId}
            options={[
              { label: 'Uncategorized', value: null },
              ...(collections.find((c) => c.id === cloneCollectionId)?.folders || []).map((f) => ({ label: f.name, value: f.id }))
            ]}
            onChange={(e) => setCloneFolderId(e.value)}
            placeholder="Uncategorized"
            className="w-full"
            disabled={!cloneCollectionId}
            showClear
          />
        </div>
      </Dialog>

      {/* Page Header */}
      <div className="page-header">
        <div className="page-header-icon">
          <i className="pi pi-database"></i>
        </div>
        <div className="page-header-text">
          <h1>Mock Response Management</h1>
          <p>Create and manage mock API responses</p>
        </div>
      </div>

      {/* Main Content: collapsible sidebar + table */}
      <div className="mocklab-split-layout">
        {sidebarVisible && (
          <div className="mocklab-sidebar">
            <div className="card h-full">
              <div className="flex align-items-center justify-content-between mb-3">
                <h5 className="mt-0 mb-0">Collections</h5>
                <div className="flex align-items-center gap-1">
                  <Button icon="pi pi-upload" rounded text size="small" onClick={() => { setImportCollectionJson(''); setImportCollectionDialog(true); }} tooltip="Import collection" tooltipOptions={{ position: 'bottom' }} />
                  <Button icon="pi pi-plus" rounded text size="small" onClick={() => { setNewCollectionName(''); setNewCollectionDescription(''); setNewCollectionColor(''); setNewCollectionDialog(true); }} tooltip="New collection" tooltipOptions={{ position: 'bottom' }} />
                  <Button icon="pi pi-angle-double-left" rounded text size="small" onClick={() => setSidebarVisible(false)} tooltip="Collapse" tooltipOptions={{ position: 'bottom' }} />
                </div>
              </div>
              <Tree
                value={treeNodes}
                selectionMode="single"
                selectionKeys={treeSelectionKey}
                onSelectionChange={onTreeSelectionChange}
                onContextMenu={onTreeContextMenu}
                contextMenuSelectionKey={contextMenuNodeKey}
                onContextMenuSelectionChange={(e) => setContextMenuNodeKey(e.value ?? null)}
                className="w-full border-none"
                filter
                filterPlaceholder="Search..."
                nodeTemplate={(node) => {
                  const nodeType = node.data?.type;
                  const hasMenu = nodeType === 'collection' || nodeType === 'folder' || nodeType === 'collectionAll' || nodeType === 'collectionUncategorized';
                  return (
                    <div
                      className="mocklab-tree-node flex align-items-center gap-2"
                      onDragOver={(e) => onTreeNodeDragOver(e, node.key)}
                      onDragLeave={onTreeNodeDragLeave}
                      onDrop={(e) => onTreeNodeDrop(e, node.data || {})}
                      style={{
                        padding: '0.15rem 0.25rem',
                        borderRadius: '4px',
                        flex: 1,
                        ...(dragOverNodeKey === node.key ? { backgroundColor: 'var(--primary-100)', outline: '2px solid var(--primary-color)' } : {})
                      }}
                    >
                      {node.data?.color ? (
                        <span
                          className="flex-shrink-0 border-circle border-1 border-400"
                          style={{ width: '0.75rem', height: '0.75rem', backgroundColor: node.data.color }}
                          title={node.data.color}
                        />
                      ) : null}
                      <span className="flex-1 white-space-nowrap overflow-hidden text-overflow-ellipsis">{node.label}</span>
                      {hasMenu && (
                        <button
                          type="button"
                          className="mocklab-tree-node-menu p-link flex align-items-center justify-content-center"
                          style={{ width: '1.25rem', height: '1.25rem', borderRadius: '3px', flexShrink: 0 }}
                          onClick={(e) => {
                            e.stopPropagation();
                            setContextMenuNodeKey(node.key);
                            setTimeout(() => {
                              if (contextMenuRef.current) contextMenuRef.current.show(e);
                            }, 0);
                          }}
                          title="Actions"
                        >
                          <i className="pi pi-ellipsis-h" style={{ fontSize: '0.75rem' }} />
                        </button>
                      )}
                    </div>
                  );
                }}
              />
              <ContextMenu model={contextMenuModel} ref={contextMenuRef} />
            </div>
          </div>
        )}
        <div className="mocklab-main-content">
          {!sidebarVisible && (
            <Button
              icon="pi pi-angle-double-right"
              rounded
              text
              size="small"
              onClick={() => setSidebarVisible(true)}
              tooltip="Show collections"
              tooltipOptions={{ position: 'right' }}
              className="mb-2"
            />
          )}
          <div className="card">
            <Toolbar className="mb-4" start={leftToolbarTemplate} end={rightToolbarTemplate} />

            <Message
              severity="info"
              text="Mock responses will be matched against incoming requests based on HTTP method, route, and query string"
              className="mb-4 w-full"
            />

            <DataTable
              value={filteredMocks}
              selection={selectedMocks}
              onSelectionChange={(e) => setSelectedMocks(e.value)}
              dataKey="id"
              paginator
              rows={10}
              rowsPerPageOptions={[5, 10, 25, 50]}
              paginatorTemplate="FirstPageLink PrevPageLink PageLinks NextPageLink LastPageLink CurrentPageReport RowsPerPageDropdown"
              currentPageReportTemplate="Showing {first} to {last} of {totalRecords} mocks"
              globalFilter={globalFilter}
              header={header}
              loading={loading}
              stripedRows
              rowHover
              emptyMessage="No mock responses found."
              size="small"
              scrollable
              scrollHeight="flex"
              tableStyle={{ minWidth: '50rem' }}
            >
              <Column selectionMode="multiple" exportable={false} frozen style={{ width: '3rem' }} />
              <Column body={dragHandleTemplate} exportable={false} style={{ width: '2.5rem' }} />
              <Column field="httpMethod" header="Method" sortable body={httpMethodBodyTemplate} style={{ width: '6rem' }} />
              <Column field="route" header="Route" sortable style={{ minWidth: '14rem' }} />
              <Column header="Status" body={statusCodeBodyTemplate} style={{ width: '5.5rem' }} />
              <Column
                header="Delay"
                body={(rowData) => {
                  const delayMs = getDefaultResponse(rowData)?.delayMs;
                  return delayMs ? <Tag value={`${delayMs}ms`} severity="warning" /> : <span className="text-color-secondary">-</span>;
                }}
                style={{ width: '5.5rem' }}
              />
              <Column
                header="Features"
                body={featuresBodyTemplate}
                style={{ minWidth: '9rem' }}
              />
              <Column
                field="description"
                header="Description"
                body={(rowData) => rowData.description || <span className="text-color-secondary">-</span>}
                style={{ minWidth: '10rem' }}
              />
              {showCollectionColumn && (
                <Column
                  field="collectionId"
                  header="Collection"
                  body={(rowData) => {
                    const col = collections.find(c => c.id === rowData.collectionId);
                    return col ? (
                      <Tag value={col.name} style={{ backgroundColor: col.color || '#6366f1', color: '#fff' }} />
                    ) : (
                      <span className="text-color-secondary">-</span>
                    );
                  }}
                  style={{ minWidth: '7rem' }}
                />
              )}
              <Column field="isActive" header="Active" sortable body={statusBodyTemplate} style={{ width: '5.5rem' }} />
              <Column body={actionBodyTemplate} exportable={false} frozen alignFrozen="right" style={{ width: '14rem' }} />
            </DataTable>
          </div>
        </div>
      </div>

      <MockDialog
        visible={mockDialog}
        initialMock={mock}
        isEditMode={isEditMode}
        collections={collections}
        onHide={hideDialog}
        onSave={saveMock}
        onOpenTemplates={() => setTemplateVariablesModalVisible(true)}
        toastRef={toast}
      />

      <TemplateVariablesModal visible={templateVariablesModalVisible} onHide={() => setTemplateVariablesModalVisible(false)} />

      {/* cURL Import Dialog */}
      <Dialog
        visible={curlDialog}
        style={{ width: 'min(700px, 95vw)' }}
        header="Import from cURL"
        modal
        className="p-fluid"
        onHide={() => { setCurlDialog(false); setCurlCommand(''); }}
        breakpoints={{ '960px': '90vw', '641px': '95vw' }}
        footer={
          <>
            <Button label="Cancel" icon="pi pi-times" outlined severity="secondary" onClick={() => { setCurlDialog(false); setCurlCommand(''); }} />
            <Button label="Import" icon="pi pi-download" onClick={importFromCurl} loading={curlLoading} />
          </>
        }
      >
        <div className="field">
          <label htmlFor="curlInput">cURL Command</label>
          <InputTextarea
            id="curlInput"
            value={curlCommand}
            onChange={(e) => setCurlCommand(e.target.value)}
            rows={8}
            autoResize
            placeholder={"curl -X GET https://api.example.com/users \\\n  -H 'Accept: application/json'"}
            style={{ fontFamily: 'monospace', fontSize: '0.85rem' }}
          />
          <small>Paste a cURL command. It will be executed and the response will be saved as a mock.</small>
        </div>
      </Dialog>

      {/* OpenAPI Import Dialog */}
      <Dialog
        visible={openApiDialog}
        style={{ width: 'min(800px, 95vw)' }}
        header="Import from OpenAPI (Swagger) JSON"
        modal
        className="p-fluid"
        onHide={() => { setOpenApiDialog(false); setOpenApiJson(''); }}
        breakpoints={{ '960px': '90vw', '641px': '95vw' }}
        footer={
          <>
            <Button label="Cancel" icon="pi pi-times" outlined severity="secondary" onClick={() => { setOpenApiDialog(false); setOpenApiJson(''); }} />
            <Button label="Import" icon="pi pi-file-import" onClick={importFromOpenApi} loading={openApiLoading} />
          </>
        }
      >
        <div className="field">
          <label htmlFor="openApiInput">OpenAPI JSON</label>
          <InputTextarea
            id="openApiInput"
            value={openApiJson}
            onChange={(e) => setOpenApiJson(e.target.value)}
            rows={12}
            autoResize
            placeholder='{"openapi": "3.0.0", "paths": { ... }}'
            style={{ fontFamily: 'monospace', fontSize: '0.85rem' }}
          />
          <small>Paste an OpenAPI/Swagger JSON specification. A mock will be created for each path + method combination.</small>
        </div>
      </Dialog>

      {/* Import Collection Dialog */}
      <Dialog
        visible={importCollectionDialog}
        style={{ width: 'min(800px, 95vw)' }}
        header="Import Collection"
        modal
        className="p-fluid"
        onHide={() => { setImportCollectionDialog(false); setImportCollectionJson(''); }}
        breakpoints={{ '960px': '90vw', '641px': '95vw' }}
        footer={
          <>
            <Button label="Cancel" icon="pi pi-times" outlined severity="secondary" onClick={() => { setImportCollectionDialog(false); setImportCollectionJson(''); }} />
            <Button label="Import" icon="pi pi-upload" onClick={importCollectionFromJson} loading={importCollectionLoading} disabled={!importCollectionJson.trim()} />
          </>
        }
      >
        <div className="field mb-3">
          <label className="font-semibold mb-2 block">Upload JSON File</label>
          <FileUpload
            mode="basic"
            accept=".json,application/json"
            maxFileSize={5000000}
            auto
            chooseLabel="Choose JSON File"
            chooseOptions={{ icon: 'pi pi-file', className: 'p-button-outlined' }}
            customUpload
            uploadHandler={onCollectionFileUpload}
          />
          <small>Upload a .json file exported from Mocklab</small>
        </div>

        <div className="flex align-items-center gap-2 my-3">
          <hr className="flex-1 border-top-1 surface-border" />
          <span className="text-color-secondary text-sm font-semibold">OR</span>
          <hr className="flex-1 border-top-1 surface-border" />
        </div>

        <div className="field">
          <label htmlFor="importCollectionJson" className="font-semibold mb-2 block">Paste JSON</label>
          <InputTextarea
            id="importCollectionJson"
            value={importCollectionJson}
            onChange={(e) => setImportCollectionJson(e.target.value)}
            rows={10}
            autoResize
            placeholder='{"collection": {"name": "...", "description": "..."}, "mocks": [...]}'
            style={{ fontFamily: 'monospace', fontSize: '0.85rem' }}
          />
          <small>Paste the exported collection JSON here</small>
        </div>

        {importCollectionJson.trim() && (
          <Message severity="success" text="JSON loaded and ready for import." className="w-full mt-2" />
        )}
      </Dialog>
    </div>
  );
}
