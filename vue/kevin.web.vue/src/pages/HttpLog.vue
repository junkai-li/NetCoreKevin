<template>
  <div class="management-container">
    <a-card class="management-card">
      <template #title>
        <div class="card-header">
          <div class="header-title">
            <SafetyCertificateOutlined class="title-icon" />
            <span>操作日志管理</span>
          </div>
        </div>
      </template>

      <div class="toolbar"> 
        <div class="toolbar-left">
          <a-input-search
            v-model:value="searchKeyword"
            class="filter-field filter-w-lg"
            placeholder="搜索操作日志..."
            allow-clear
            @search="onSearch"
          />
          <a-range-picker
            v-model:value="dateRange"
            show-time
            value-format="YYYY-MM-DD HH:mm:ss"
            :placeholder="['开始时间', '结束时间']"
            class="filter-field filter-range-time"
            @change="onFilterChange"
          />
          <a-input
            v-model:value="filterUserName"
            placeholder="登录人"
            class="filter-field filter-w-xs"
            allow-clear
            @press-enter="onFilterChange"
          />
          <a-input
            v-model:value="filterOperateType"
            placeholder="操作类型"
            class="filter-field filter-w-xs"
            allow-clear
            @press-enter="onFilterChange"
          />
          <a-select
            v-model:value="filterHttpMethod"
            :options="httpMethodOptions"
            placeholder="请求方法"
            class="filter-field filter-w-xs"
            allow-clear
            @change="onFilterChange"
          />
          <a-input
            v-model:value="filterIp"
            placeholder="IP"
            class="filter-field filter-w-xs"
            allow-clear
            @press-enter="onFilterChange"
          />
          <a-input
            v-model:value="filterHttpAction"
            placeholder="接口地址"
            class="filter-field filter-w-md"
            allow-clear
            @press-enter="onFilterChange"
          />
          <a-input
            v-model:value="filterHttpBody"
            placeholder="请求内容"
            class="filter-field filter-w-sm"
            allow-clear
            @press-enter="onFilterChange"
          />
          <div class="filter-actions">
            <a-button type="primary" @click="onFilterChange">
              <template #icon>
                <SearchOutlined />
              </template>
              查询
            </a-button>
            <a-button @click="resetFilter">
              <template #icon>
                <ReloadOutlined />
              </template>
              重置
            </a-button>
          </div>
        </div>
        <div class="toolbar-right">
          <a-dropdown>
            <a-button class="toolbar-button">
              <BarsOutlined />
              列设置
            </a-button>
            <template #overlay>
              <a-menu>
                <a-menu-item v-for="column in columns" :key="column.key">
                  <a-checkbox
                    :checked="!hiddenColumns.includes(column.dataIndex)"
                    @change="(e) => toggleColumn(column.dataIndex, e.target.checked)"
                  >
                    {{ column.title }}
                  </a-checkbox>
                </a-menu-item>
              </a-menu>
            </template>
          </a-dropdown>
        </div>
      </div>
      <div class="table-container">
        <a-table
          :columns="visibleColumns"
          :data-source="dataSource"
          :pagination="pagination"
          :scroll="{ x: 1200 }"
          :loading="loading"
          @change="handleTableChange"
          class="my-table"
        > 
        </a-table>
      </div>
    </a-card> 
  </div>
</template>

<script setup>
import "../css/MyTable.css";
import "../css/buttons.css";
import "../css/management.css";
import { ref, onMounted, computed } from "vue";
import {
  SafetyCertificateOutlined, 
  BarsOutlined,
  SearchOutlined,
  ReloadOutlined,
} from "@ant-design/icons-vue";
import { message } from "ant-design-vue"; 
import { GetHttpLogPageData } from "@/api/log"; 
// 隐藏的列
const hiddenColumns = ref([]); 
// 计算可见列
const visibleColumns = computed(() => {
  return columns.value.filter(
    (column) => !hiddenColumns.value.includes(column.dataIndex)
  );
});
// 切换列显示/隐藏
const toggleColumn = (dataIndex, visible) => {
  if (visible) {
    hiddenColumns.value = hiddenColumns.value.filter((col) => col !== dataIndex);
  } else {
    hiddenColumns.value.push(dataIndex);
  }
};
// 操作日志数据
const dataSource = ref([]);
// 表格列定义
const columns = ref([
  {
    title: "创建时间",
    dataIndex: "createTime",
    key: "createTime",
    width: 150,ellipsis: true,
   },
  {
    title: "登录人",
    dataIndex: "userName",
    key: "userName", 
    width: 100
  },
   {
    title: "操作类型",
    dataIndex: "operateType",
    key: "operateType",
    width: 150
  },
  {
    title: "操作备注",
    dataIndex: "operateRemark",
    key: "operateRemark",
    width: 200
  }, 
  {
    title: "IP",
    dataIndex: "ip",
    key: "ip",
    width: 100, ellipsis: true,
  },  {
    title: "设备",
    dataIndex: "device",
    key: "device",
    width: 200,
     ellipsis: true,
  },
  {
    title: "HttpUrl",
    dataIndex: "httpUrl",
    key: "httpUrl",
     ellipsis: true,
  }, {
    title: "请求内容",
    dataIndex: "httpBody",
    key: "httpBody", ellipsis: true,
  },
  {
    title: "请求方法",
    dataIndex: "httpMethod",width: 100,
    key: "httpMethod", ellipsis: true,
  }, {
    title: "请求url不带参数",
    dataIndex: "httpAction",
    key: "httpAction", ellipsis: true,
  }
]);
// 数据加载状态
const loading = ref(false); 
// 分页配置
const pagination = ref({
  current: 1,
  pageSize: 10,
  total: 0,
  showSizeChanger: true,
  showQuickJumper: true,
  showTotal: (total) => `共 ${total} 条记录`,
});  
// 搜索关键字
const searchKeyword = ref(""); 
// 筛选条件
const dateRange = ref([]);
const filterUserName = ref("");
const filterOperateType = ref("");
const filterHttpMethod = ref(undefined);
const filterIp = ref("");
const filterHttpAction = ref("");
const filterHttpBody = ref("");
const httpMethodOptions = ["GET", "POST", "PUT", "DELETE", "PATCH"].map((v) => ({
  value: v,
  label: v,
}));
// 搜索处理
const onSearch = (value) => {
  searchKeyword.value = value;
  pagination.value.current = 1;
  loadPermData();
};
// 筛选条件变化
const onFilterChange = () => {
  pagination.value.current = 1;
  loadPermData();
};
// 重置筛选
const resetFilter = () => {
  dateRange.value = [];
  searchKeyword.value = "";
  filterUserName.value = "";
  filterOperateType.value = "";
  filterHttpMethod.value = undefined;
  filterIp.value = "";
  filterHttpAction.value = "";
  filterHttpBody.value = "";
  pagination.value.current = 1;
  loadPermData();
};

// 加载操作日志数据
const loadPermData = async () => {
  try {
    const hasRange = dateRange.value && dateRange.value.length === 2;
    const params = {
      pageNum: pagination.value.current,
      pageSize: pagination.value.pageSize,
      searchKey: searchKeyword.value,
      StartTime: hasRange ? dateRange.value[0] : null,
      EndTime: hasRange ? dateRange.value[1] : null,
      userName: filterUserName.value || "",
      operateType: filterOperateType.value || "",
      httpMethod: filterHttpMethod.value || "",
      ip: filterIp.value || "",
      httpAction: filterHttpAction.value || "",
      httpBody: filterHttpBody.value || "",
    };
    loading.value = true;
    const response = await GetHttpLogPageData(params);
    loading.value = false;
    if (response && response.data) {
      dataSource.value = response.data.data.map((item) => ({
        ...item,
        key: item.id,
      }));
      pagination.value.total = response.data.total;
    }
  } catch (error) {
    loading.value = false;
    console.error("加载操作日志数据失败:", error);
    message.error("加载操作日志数据失败: " + (error.message || "未知错误"));
  } finally {
    loading.value = false;
  }
}; 
// 表格变化处理
const handleTableChange = (pager, filters, sorter) => {
  console.log("表格变化:", pager, filters, sorter);
  pagination.value.current = pager.current;
  pagination.value.pageSize = pager.pageSize;
  loadPermData();
};  

// 组件挂载时的初始化
onMounted(() => {
  console.log("操作日志管理页面已加载");
  loadPermData();
});
</script>
