<script setup lang="ts">
import { ref } from 'vue';
import { ElMessage } from 'element-plus';
import { createReceipt } from '../api/receipt';
import type { ReceiptLineDto, ReceiptSubmitDto } from '../types/api';

const rcNumber = ref('');
const poNumber = ref('');
const supplierCode = ref('');
const receivedQty = ref(0);
const receiptDate = ref(new Date().toISOString().slice(0, 10));
const externalReceiptId = ref('');
const creator = ref('');

// 收货单行（骨架期支持多行，至少一行）
const lines = ref<ReceiptLineDto[]>([
  { rcLineNo: 1, poNumber: '', poLineNo: '', sequenceNo: 1, materialCode: '', orderQty: 0, receivedQty: 0 },
]);

const submitting = ref(false);
const result = ref<{ isDuplicate: boolean; orderNos: string[] } | null>(null);

function addLine() {
  lines.value.push({
    rcLineNo: lines.value.length + 1,
    poNumber: '',
    poLineNo: '',
    sequenceNo: 1,
    materialCode: '',
    orderQty: 0,
    receivedQty: 0,
  });
}

function removeLine(idx: number) {
  if (lines.value.length <= 1) return;
  lines.value.splice(idx, 1);
}

async function onSubmit() {
  if (!rcNumber.value) {
    ElMessage.warning('收货单号不能为空');
    return;
  }
  if (lines.value.some((l) => !l.materialCode)) {
    ElMessage.warning('每行物料编码不能为空');
    return;
  }
  const dto: ReceiptSubmitDto = {
    rcNumber: rcNumber.value,
    poNumber: poNumber.value || null,
    supplierCode: supplierCode.value || null,
    receivedQty: receivedQty.value,
    receiptDate: receiptDate.value,
    externalReceiptId: externalReceiptId.value || null,
    source: 'Api',
    creator: creator.value || null,
    lines: lines.value,
  };
  submitting.value = true;
  try {
    const res = await createReceipt(dto);
    result.value = res;
    if (res.isDuplicate) {
      ElMessage.info('该收货单已处理（幂等命中），返回已存在检验单');
    } else {
      ElMessage.success(`已生成 ${res.orderNos.length} 张检验单：${res.orderNos.join(', ')}`);
    }
  } catch (e: any) {
    // 拦截器已提示
  } finally {
    submitting.value = false;
  }
}
</script>

<template>
  <div class="receipt-page">
    <el-card class="card">
      <template #header><span class="card-title">收货建单（POST /api/receipt，幂等生成检验单）</span></template>
      <el-form label-width="120px" label-position="right">
        <el-row :gutter="16">
          <el-col :span="8">
            <el-form-item label="收货单号 RC"><el-input v-model="rcNumber" placeholder="唯一，建议带日期" /></el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="外部单据 ID"><el-input v-model="externalReceiptId" placeholder="幂等键（可选）" /></el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="供应商"><el-input v-model="supplierCode" /></el-form-item>
          </el-col>
        </el-row>
        <el-row :gutter="16">
          <el-col :span="8">
            <el-form-item label="采购订单"><el-input v-model="poNumber" /></el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="收货日期"><el-date-picker v-model="receiptDate" type="date" value-format="YYYY-MM-DD" style="width: 100%" /></el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="实收总数"><el-input-number v-model="receivedQty" :min="0" /></el-form-item>
          </el-col>
        </el-row>

        <el-divider>收货单行（一行 = 一检验单）</el-divider>
        <el-table :data="lines" border style="width: 100%">
          <el-table-column label="RC 行号" width="110">
            <template #default="{ row }"><el-input-number v-model="row.rcLineNo" :min="1" size="small" /></template>
          </el-table-column>
          <el-table-column label="物料编码" min-width="140">
            <template #default="{ row }"><el-input v-model="row.materialCode" size="small" /></template>
          </el-table-column>
          <el-table-column label="PO 行号" width="120">
            <template #default="{ row }"><el-input v-model="row.poLineNo" size="small" /></template>
          </el-table-column>
          <el-table-column label="序次 Seq" width="110">
            <template #default="{ row }"><el-input-number v-model="row.sequenceNo" :min="1" size="small" /></template>
          </el-table-column>
          <el-table-column label="订单数" width="100">
            <template #default="{ row }"><el-input-number v-model="row.orderQty" :min="0" size="small" /></template>
          </el-table-column>
          <el-table-column label="实收数" width="100">
            <template #default="{ row }"><el-input-number v-model="row.receivedQty" :min="0" size="small" /></template>
          </el-table-column>
          <el-table-column label="操作" width="90">
            <template #default="{ $index }">
              <el-button text type="danger" size="small" @click="removeLine($index)">删除</el-button>
            </template>
          </el-table-column>
        </el-table>
        <el-button class="mt" @click="addLine">＋ 添加行</el-button>
      </el-form>

      <div class="actions">
        <el-button type="primary" :loading="submitting" @click="onSubmit">推送收货单，生成检验单</el-button>
      </div>

      <el-alert
        v-if="result"
        class="mt"
        :type="result.isDuplicate ? 'info' : 'success'"
        :closable="false"
        :title="result.isDuplicate ? '幂等命中：已存在检验单' : '已生成检验单'"
        :description="result.isDuplicate ? '该外部单据已处理，未重复建单。' : `检验单号：${result.orderNos.join(', ')}`"
      />
    </el-card>
  </div>
</template>

<style scoped>
.receipt-page {
  max-width: 1100px;
  margin: 0 auto;
}
.card-title {
  font-weight: 600;
  font-size: 15px;
}
.actions {
  margin-top: 16px;
}
.mt {
  margin-top: 12px;
}
</style>
