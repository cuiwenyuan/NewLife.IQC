<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue';
import { ElMessage, ElMessageBox } from 'element-plus';
import {
  deleteSupplierContact,
  getSupplierContacts,
  saveSupplierContact,
} from '../api/supplierContact';
import type {
  SupplierContactItemDto,
  SupplierContactSupplierDto,
} from '../types/api';

const loading = ref(false);
const keyword = ref('');
const suppliers = ref<SupplierContactSupplierDto[]>([]);
const contacts = ref<SupplierContactItemDto[]>([]);
const selectedCode = ref('');
const serverTime = ref('');
// 左侧供应商列表服务端分页：不把整张供应商表拉到浏览器（2026-12-09）
const pageIndex = ref(1);
const pageSize = ref(50);
const totalCount = ref(0);

// 当前页里未必包含选中项（选中后翻页/搜索），所以标题从已加载的当前页找；找不到时仍保留右侧联系人
const selected = computed(() => suppliers.value.find((s) => s.supplierCode === selectedCode.value) ?? null);

async function load(code = selectedCode.value, page = pageIndex.value) {
  loading.value = true;
  try {
    const board = await getSupplierContacts(code || null, keyword.value, page, pageSize.value);
    suppliers.value = board.suppliers;
    contacts.value = board.contacts;
    serverTime.value = board.serverTime;
    totalCount.value = board.totalCount;
    pageIndex.value = board.pageIndex;

    // 选中项不在当前页是正常现象（翻页后右栏仍是刚才那家），不能再把它清空
    if (!selectedCode.value && suppliers.value.length > 0) await pick(suppliers.value[0].supplierCode);
  } catch {
    suppliers.value = [];
    contacts.value = [];
    totalCount.value = 0;
  } finally {
    loading.value = false;
  }
}

async function pick(code: string) {
  selectedCode.value = code;
  contacts.value = [];
  try {
    const board = await getSupplierContacts(code, keyword.value, pageIndex.value, pageSize.value);
    contacts.value = board.contacts;
    suppliers.value = board.suppliers;
    serverTime.value = board.serverTime;
    totalCount.value = board.totalCount;
    pageIndex.value = board.pageIndex;
  } catch {
    contacts.value = [];
  }
}

function search() {
  pageIndex.value = 1;
  load(selectedCode.value, 1);
}

function changePage(page: number) {
  pageIndex.value = page;
  load(selectedCode.value, page);
}

// ---- 编辑弹窗 ----
const dlg = reactive({
  visible: false,
  submitting: false,
  id: 0,
  contactName: '',
  email: '',
  phone: '',
  enable: true,
  isPrimary: false,
});

function openCreate() {
  if (!selectedCode.value) {
    ElMessage.warning('请先选择供应商');
    return;
  }
  dlg.id = 0;
  dlg.contactName = '';
  dlg.email = '';
  dlg.phone = '';
  dlg.enable = true;
  // 该供应商还没有任何一个联系人时，默认就是主联系人（服务端也会自动这样处理）
  dlg.isPrimary = contacts.value.length === 0;
  dlg.visible = true;
}

function openEdit(row: SupplierContactItemDto) {
  dlg.id = row.id;
  dlg.contactName = row.contactName;
  dlg.email = row.email ?? '';
  dlg.phone = row.phone ?? '';
  dlg.enable = row.enable;
  dlg.isPrimary = row.isPrimary;
  dlg.visible = true;
}

async function submit() {
  if (!selectedCode.value) return;
  if (!dlg.contactName.trim()) {
    ElMessage.warning('联系人姓名不能为空');
    return;
  }
  if (dlg.isPrimary && !dlg.email.trim()) {
    ElMessage.warning('主联系人必须填邮箱（报告发送要用它作收件人）');
    return;
  }
  dlg.submitting = true;
  try {
    const res = await saveSupplierContact({
      id: dlg.id,
      supplierCode: selectedCode.value,
      contactName: dlg.contactName.trim(),
      email: dlg.email.trim() || null,
      phone: dlg.phone.trim() || null,
      isPrimary: dlg.isPrimary,
      enable: dlg.enable,
    });
    // 服务端会带回副作用说明（自动设主、原主已取消、主联系人已移交），直接展示，避免用户困惑
    ElMessage.success(res.message || '已保存');
    dlg.visible = false;
    await load(selectedCode.value);
  } catch (e: any) {
    const status = e?.response?.status;
    const msg = (e.response?.data as any)?.message;
    if (status === 400 && msg) ElMessage.warning(msg);
    // 其余由 http 拦截器提示
  } finally {
    dlg.submitting = false;
  }
}

/** 快捷设为主联系人：按现有字段原样保存 + isPrimary=true（服务端会自动取消旧主）。 */
async function setPrimary(row: SupplierContactItemDto) {
  try {
    const res = await saveSupplierContact({
      id: row.id,
      supplierCode: row.supplierCode,
      contactName: row.contactName,
      email: row.email,
      phone: row.phone,
      isPrimary: true,
      enable: row.enable,
    });
    ElMessage.success(res.message || '已设为主联系人');
    await load(selectedCode.value);
  } catch (e: any) {
    const msg = (e?.response?.data as any)?.message;
    if (msg) ElMessage.warning(msg);
  }
}

async function remove(row: SupplierContactItemDto) {
  try {
    await ElMessageBox.confirm(
      `确定删除联系人「${row.contactName}」？`
        + (row.isPrimary ? '它是主联系人，删除后会自动移交给其它可用联系人（没有候选则会提示缺少收件人）。' : ''),
      '删除联系人',
      { type: 'warning', confirmButtonText: '删除', cancelButtonText: '取消' },
    );
  } catch {
    return;
  }
  try {
    const res = await deleteSupplierContact(row.id);
    ElMessage.success(res.message || '已删除');
    await load(selectedCode.value);
  } catch {
    // 拦截器已提示
  }
}

function formatTime(value?: string | null): string {
  if (!value) return '—';
  const at = value.indexOf('T');
  return at > 0 ? `${value.slice(0, at)} ${value.slice(at + 1, at + 8)}` : value;
}

onMounted(() => load(''));
</script>

<template>
  <div class="contact-page">
    <el-card class="col-left" v-loading="loading && suppliers.length === 0">
      <template #header>
        <div class="card-head">
          <span class="card-title">
            供应商
            <span v-if="totalCount > 0" class="sup-total">共 {{ totalCount }} 家</span>
          </span>
          <span class="as-of">{{ serverTime }}</span>
        </div>
      </template>

      <el-input
        v-model="keyword"
        placeholder="搜索供应商编码 / 名称"
        clearable
        @keyup.enter="search"
        @clear="search"
        class="search"
      >
        <template #append>
          <el-button @click="search">搜索</el-button>
        </template>
      </el-input>

      <el-scrollbar height="560px">
        <div
          v-for="s in suppliers"
          :key="s.supplierCode"
          class="sup-row"
          :class="{ active: s.supplierCode === selectedCode }"
          @click="pick(s.supplierCode)"
        >
          <div class="sup-main">
            <div class="sup-code">{{ s.supplierCode }}</div>
            <div class="sup-name">{{ s.name || '（无名称）' }}</div>
          </div>
          <div class="sup-side">
            <el-tag v-if="s.contactCount === 0" type="info" size="small" effect="plain">无联系人</el-tag>
            <el-tooltip v-else-if="!s.hasUsablePrimary" content="没有可用的主联系人，报告发送解析不到收件人" placement="left">
              <el-tag type="danger" size="small" effect="plain">{{ s.contactCount }} 人 · 缺主</el-tag>
            </el-tooltip>
            <el-tag v-else type="success" size="small" effect="plain">{{ s.contactCount }} 人</el-tag>
          </div>
        </div>

        <el-empty v-if="suppliers.length === 0" description="没有匹配的供应商" :image-size="60" />
      </el-scrollbar>

      <div class="sup-footer">
        <el-pagination
          v-model:current-page="pageIndex"
          :page-size="pageSize"
          :total="totalCount"
          layout="prev, pager, next"
          :pager-count="5"
          small
          background
          @current-change="changePage"
        />
      </div>
    </el-card>

    <el-card class="col-right">
      <template #header>
        <div class="card-head">
          <span class="card-title">
            联系人
            <span v-if="selected" class="sub">· {{ selected.supplierCode }} {{ selected.name || '' }}</span>
          </span>
          <el-button type="primary" :disabled="!selectedCode" @click="openCreate">新增联系人</el-button>
        </div>
      </template>

      <el-empty v-if="!selectedCode" description="请在左侧选择供应商" :image-size="70" />

      <template v-else>
        <el-alert
          v-if="selected && !selected.hasUsablePrimary"
          type="warning"
          :closable="false"
          show-icon
          class="note"
          title="该供应商暂无可用主联系人（需启用且有邮箱），发送报告时无法自动解析收件人。"
        />

        <el-table :data="contacts" v-loading="loading" border stripe style="width:100%">
          <el-table-column label="联系人" min-width="150">
            <template #default="{ row }">
              <span class="name">{{ row.contactName }}</span>
              <el-tag v-if="row.isPrimary" type="warning" size="small" effect="light" class="primary-tag">主联系人</el-tag>
            </template>
          </el-table-column>
          <el-table-column label="邮箱（发报告用）" min-width="200">
            <template #default="{ row }">
              <span v-if="row.email">{{ row.email }}</span>
              <span v-else class="sub">— 未填，不能作为收件人</span>
            </template>
          </el-table-column>
          <el-table-column prop="phone" label="电话" width="150">
            <template #default="{ row }">{{ row.phone || '—' }}</template>
          </el-table-column>
          <el-table-column label="状态" width="90" align="center">
            <template #default="{ row }">
              <el-tag :type="row.enable ? 'success' : 'info'" size="small" effect="plain">
                {{ row.enable ? '启用' : '停用' }}
              </el-tag>
            </template>
          </el-table-column>
          <el-table-column label="最后更新" width="170">
            <template #default="{ row }">
              <div>{{ formatTime(row.updateTime) }}</div>
              <div class="sub">{{ row.updateUserName || row.createUserName || '—' }}</div>
            </template>
          </el-table-column>
          <el-table-column label="操作" fixed="right" width="200">
            <template #default="{ row }">
              <el-button text type="primary" @click="openEdit(row)">编辑</el-button>
              <el-button
                v-if="!row.isPrimary"
                text
                type="warning"
                :disabled="!row.enable || !row.email"
                @click="setPrimary(row)"
              >设为主联系人</el-button>
              <el-button text type="danger" @click="remove(row)">删除</el-button>
            </template>
          </el-table-column>
        </el-table>

        <div v-if="contacts.length === 0" class="hint">
          该供应商还没有联系人。报告发送依赖主联系人邮箱，建议至少维护一个启用且带邮箱的联系人。
        </div>
      </template>
    </el-card>

    <el-dialog v-model="dlg.visible" :title="dlg.id > 0 ? '编辑联系人' : '新增联系人'" width="480px">
      <el-form label-width="96px">
        <el-form-item label="联系人" required>
          <el-input v-model="dlg.contactName" maxlength="50" placeholder="姓名" />
        </el-form-item>
        <el-form-item label="邮箱">
          <el-input v-model="dlg.email" maxlength="100" placeholder="name@supplier.com" />
          <div class="form-hint">发报告用；主联系人必填，普通联系人可不填（但不能作为收件人）。</div>
        </el-form-item>
        <el-form-item label="电话">
          <el-input v-model="dlg.phone" maxlength="30" placeholder="选填" />
        </el-form-item>
        <el-form-item label="启用">
          <el-switch v-model="dlg.enable" />
        </el-form-item>
        <el-form-item label="主联系人">
          <el-switch v-model="dlg.isPrimary" :disabled="!dlg.enable" />
          <div class="form-hint">每个供应商最多一个主联系人；勾选后原主联系人会自动取消。</div>
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="dlg.visible = false">取消</el-button>
        <el-button type="primary" :loading="dlg.submitting" @click="submit">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.contact-page {
  max-width: 1440px;
  margin: 0 auto;
  display: grid;
  grid-template-columns: 360px minmax(0, 1fr);
  gap: 16px;
  align-items: start;
}
.col-left,
.col-right {
  min-width: 0;
}
.card-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
}
.card-title {
  font-weight: 600;
  font-size: 15px;
}
.sub {
  font-size: 12px;
  color: #a8abb2;
  font-weight: 400;
}
.as-of {
  font-size: 12px;
  color: #c0c4cc;
}
.search {
  margin-bottom: 10px;
}
.sup-footer {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  margin-top: 8px;
}
.sup-total {
  margin-left: 6px;
  font-size: 12px;
  font-weight: 400;
  color: #909399;
  white-space: nowrap;
}
.sup-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  padding: 8px 10px;
  border-radius: 6px;
  cursor: pointer;
  border: 1px solid transparent;
}
.sup-row:hover {
  background: #f5f7fa;
}
.sup-row.active {
  background: #f2f7fc;
  border-color: #185fa5;
}
.sup-main {
  min-width: 0;
}
.sup-code {
  font-size: 13px;
  font-weight: 600;
}
.sup-name {
  font-size: 12px;
  color: #909399;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.sup-side {
  flex: none;
}
.note {
  margin-bottom: 12px;
}
.name {
  font-size: 13px;
}
.primary-tag {
  margin-left: 8px;
}
.hint {
  margin-top: 12px;
  padding: 10px 12px;
  background: #fafafa;
  border: 1px dashed #e4e7ed;
  border-radius: 6px;
  font-size: 12px;
  color: #909399;
}
.form-hint {
  font-size: 12px;
  color: #a8abb2;
  line-height: 1.5;
}
</style>
