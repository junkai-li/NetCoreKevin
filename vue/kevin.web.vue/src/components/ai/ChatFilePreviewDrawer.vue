<template>
  <a-drawer
    :open="open"
    placement="right"
    :width="drawerWidth"
    :title="displayName"
    destroy-on-close
    @close="handleClose"
  >
    <a-spin :spinning="loading">
      <div v-if="errorText" class="preview-fallback">
        <a-empty :description="errorText" />
      </div>

      <!-- Markdown：marked 渲染（DOMPurify 清洗防 XSS） -->
      <div v-else-if="renderType === 'markdown'" class="md-content" v-html="markdownHtml"></div>

      <!-- HTML：sandbox iframe 隔离渲染，禁止访问父页面 -->
      <iframe
        v-else-if="renderType === 'html' && htmlContent"
        class="html-frame"
        sandbox="allow-scripts"
        :srcdoc="htmlContent"
      ></iframe>

      <!-- 文本/JSON/CSV 等：文本插值渲染，禁止 v-html 防 XSS -->
      <pre v-else-if="renderType === 'text'" class="content-text">{{ truncatedText }}</pre>

      <!-- Pdf：blob 预览 -->
      <iframe
        v-else-if="renderType === 'pdf' && blobUrl"
        :src="blobUrl"
        class="pdf-frame"
        frameborder="0"
      ></iframe>

      <!-- 图片：blob 预览 -->
      <div v-else-if="renderType === 'image' && blobUrl" class="image-wrap">
        <img :src="blobUrl" class="image-preview" />
      </div>

      <!-- 音频：blob 预览 -->
      <div v-else-if="renderType === 'audio' && blobUrl" class="audio-wrap">
        <audio controls :src="blobUrl"></audio>
      </div>

      <!-- Word：docx-preview 在线渲染 -->
      <div v-else-if="renderType === 'word'" class="office-wrap">
        <div ref="docxContainer" class="docx-container"></div>
      </div>

      <!-- Excel：SheetJS 转 HTML 表格渲染 -->
      <div v-else-if="renderType === 'excel'" class="excel-wrap" v-html="excelHtml"></div>

      <!-- PPTX：pptx-preview 在线渲染 -->
      <div v-else-if="renderType === 'pptx'" class="office-wrap">
        <div ref="pptxContainer" class="pptx-container"></div>
      </div>
    </a-spin>
  </a-drawer>
</template>

<script setup>
/* global defineProps, defineEmits */
import { ref, computed, watch, nextTick, onUnmounted } from 'vue';
import { marked } from 'marked';
import DOMPurify from 'dompurify';

// marked 配置（与 MyAIChat 同口径：GFM + 换行转 <br>）
marked.setOptions({ gfm: true, breaks: true });

const props = defineProps({
  open: { type: Boolean, default: false },
  // 文件对象：{ fileId, fileName }（站内预览工具返回的固定 JSON 解析而来，不含远程 URL）
  file: { type: Object, default: null },
});

const emit = defineEmits(['update:open']);

const loading = ref(false);
const errorText = ref('');
const renderType = ref('');
const blobUrl = ref('');
const textContent = ref('');
const htmlContent = ref('');
const excelHtml = ref('');
const docxContainer = ref(null);
const pptxContainer = ref(null);
let pptxPreviewer = null;

// 预览边界：超长文本/Markdown 最多渲染 10 万字符；Office 原文件超过 10MB 不渲染
const PREVIEW_MAX_CHARS = 100000;
const OFFICE_MAX_BYTES = 10 * 1024 * 1024;
const EXCEL_MAX_ROWS = 1000;

const displayName = computed(() => (props.file && props.file.fileName) || '文件预览');

const drawerWidth = computed(() => {
  const win = typeof window !== 'undefined' ? window.innerWidth : 1280;
  return Math.min(Math.max(Math.round(win * 0.6), 360), 960) + 'px';
});

const truncatedText = computed(() => {
  const raw = textContent.value || '';
  if (raw.length > PREVIEW_MAX_CHARS) {
    return raw.slice(0, PREVIEW_MAX_CHARS) + '\n\n……（内容过大已截断，仅显示前 ' + PREVIEW_MAX_CHARS + ' 字符）';
  }
  return raw;
});

// Markdown 渲染：marked 转 HTML + DOMPurify 清洗防 XSS（渲染前先截断，防止超大 DOM 卡死）
const markdownHtml = computed(() => {
  const raw = truncatedText.value || '';
  try {
    return DOMPurify.sanitize(marked.parse(raw));
  } catch (e) {
    console.warn('markdown 渲染失败，降级为纯文本:', e);
    return raw;
  }
});

// 扩展名归类
const EXT_TYPE_MAP = {
  md: 'markdown',
  markdown: 'markdown',
  html: 'html',
  htm: 'html',
  pdf: 'pdf',
  png: 'image',
  jpg: 'image',
  jpeg: 'image',
  gif: 'image',
  bmp: 'image',
  webp: 'image',
  svg: 'image',
  mp3: 'audio',
  wav: 'audio',
  m4a: 'audio',
  ogg: 'audio',
  flac: 'audio',
  aac: 'audio',
  opus: 'audio',
  amr: 'audio',
  docx: 'word',
  xlsx: 'excel',
  xls: 'excel',
  pptx: 'pptx',
  txt: 'text',
  json: 'text',
  csv: 'text',
  log: 'text',
  xml: 'text',
  yml: 'text',
  yaml: 'text',
  js: 'text',
  ts: 'text',
  css: 'text',
  scss: 'text',
  less: 'text',
  java: 'text',
  cs: 'text',
  py: 'text',
  sql: 'text',
  sh: 'text',
  bat: 'text',
  ini: 'text',
  conf: 'text',
  properties: 'text',
};

const extOf = (name) => {
  const n = (name || '').split(/[?#]/)[0].toLowerCase();
  const dot = n.lastIndexOf('.');
  return dot >= 0 ? n.slice(dot + 1) : '';
};

// 绕过 axios 全局拦截器（拦截器会把 pdf/octet-stream 响应自动触发下载，无法拿到 blob 预览）
// 只按 fileId 走站内接口拉取文件流，全程不接触远程 URL
const fetchFileBlob = async (fileId) => {
  const apiBase = process.env.VUE_APP_API_BASE_URL || '';
  const resp = await fetch(`${apiBase}/api/File/GetFile?fileid=${fileId}`, {
    method: 'GET',
    credentials: 'include',
    headers: { Authorization: `Bearer ${localStorage.getItem('token') || ''}` },
  });
  if (!resp.ok) {
    throw new Error(`HTTP ${resp.status}`);
  }
  return await resp.blob();
};

const reset = () => {
  if (blobUrl.value) {
    window.URL.revokeObjectURL(blobUrl.value);
  }
  if (pptxPreviewer) {
    try { pptxPreviewer.destroy && pptxPreviewer.destroy(); } catch (e) { /* ignore */ }
    pptxPreviewer = null;
  }
  if (docxContainer.value) docxContainer.value.innerHTML = '';
  if (pptxContainer.value) pptxContainer.value.innerHTML = '';
  excelHtml.value = '';
  blobUrl.value = '';
  textContent.value = '';
  htmlContent.value = '';
  renderType.value = '';
  errorText.value = '';
  loading.value = false;
};

const loadPreview = async () => {
  const file = props.file;
  if (!props.open || !file || !file.fileId) return;
  reset();
  loading.value = true;
  try {
    const blob = await fetchFileBlob(file.fileId);
    const ext = extOf(file.fileName);
    // 旧版 .doc/.ppt：智能体常用 Word 兼容 HTML 另存为 .doc，内容为 HTML 时走沙箱 iframe 预览；二进制旧格式无法前端解析
    if (ext === 'doc' || ext === 'ppt') {
      const headText = (await blob.slice(0, 2048).text()).trim().toLowerCase();
      if (headText.includes('<html') || headText.includes('<!doctype') || headText.includes('<body')) {
        renderType.value = 'html';
        htmlContent.value = await blob.text();
        return;
      }
      errorText.value = `旧版 Office 格式（.${ext}）暂不支持站内预览，请另存为 .${ext}x 后重试`;
      return;
    }
    let type = EXT_TYPE_MAP[ext] || '';
    if (!type) {
      const mime = (blob.type || '').toLowerCase();
      if (mime === 'application/pdf') type = 'pdf';
      else if (mime.startsWith('image/')) type = 'image';
      else if (mime.startsWith('audio/')) type = 'audio';
      else if (mime.startsWith('text/') || mime.includes('json') || mime.includes('xml')) type = 'text';
    }
    if (!type) {
      errorText.value = '暂不支持该文件类型的站内预览';
      return;
    }
    renderType.value = type;
    if (type === 'markdown' || type === 'html' || type === 'text') {
      const raw = await blob.text();
      if (type === 'html') {
        htmlContent.value = raw;
      } else {
        textContent.value = raw;
      }
    } else if (type === 'word' || type === 'excel' || type === 'pptx') {
      if (blob.size > OFFICE_MAX_BYTES) {
        errorText.value = '文件过大（超过 10MB），暂不支持站内预览';
        return;
      }
      const buffer = await blob.arrayBuffer();
      if (type === 'word') {
        await nextTick();
        if (docxContainer.value) {
          docxContainer.value.innerHTML = '';
          const { renderAsync } = await import('docx-preview');
          // ignoreWidth：按抽屉容器宽度排版，避免固定 A4 页宽产生横向滚动条
          await renderAsync(buffer, docxContainer.value, undefined, { ignoreWidth: true });
        }
      } else if (type === 'excel') {
        const XLSX = await import('xlsx');
        const workbook = XLSX.read(buffer, { type: 'array' });
        let html = '';
        workbook.SheetNames.forEach((name) => {
          html += '<div class="excel-sheet-name">' + String(name).replace(/[<>&]/g, '') + '</div>';
          const ws = workbook.Sheets[name];
          const ref = ws && ws['!ref'];
          if (ref) {
            const range = XLSX.utils.decode_range(ref);
            if (range.e.r - range.s.r + 1 > EXCEL_MAX_ROWS) {
              range.e.r = range.s.r + EXCEL_MAX_ROWS - 1;
              ws['!ref'] = XLSX.utils.encode_range(range);
              html += '<div class="excel-note">该 sheet 超过 ' + EXCEL_MAX_ROWS + ' 行，仅渲染前 ' + EXCEL_MAX_ROWS + ' 行，请下载查看完整内容</div>';
            }
          }
          html += XLSX.utils.sheet_to_html(ws);
        });
        excelHtml.value = DOMPurify.sanitize(html);
      } else {
        await nextTick();
        if (pptxContainer.value) {
          pptxContainer.value.innerHTML = '';
          // 预留 16px 余量：渲染后出现纵向滚动条会挤窄容器，避免幻灯片横向溢出
          const width = Math.min(Math.max(pptxContainer.value.clientWidth - 16, 320), 1200);
          const { init } = await import('pptx-preview');
          pptxPreviewer = init(pptxContainer.value, { width, mode: 'list' });
          await pptxPreviewer.preview(buffer);
        }
      }
    } else {
      const fallbackMime = type === 'pdf' ? 'application/pdf' : (type === 'image' ? 'image/png' : 'audio/mpeg');
      blobUrl.value = window.URL.createObjectURL(new Blob([blob], { type: blob.type || fallbackMime }));
    }
  } catch (error) {
    console.error('站内文件预览加载失败:', error);
    errorText.value = '预览加载失败';
  } finally {
    loading.value = false;
  }
};

const handleClose = () => {
  reset();
  emit('update:open', false);
};

watch(
  () => [props.open, props.file ? props.file.fileId : ''],
  ([open]) => {
    if (open) {
      loadPreview();
    } else {
      reset();
    }
  }
);

onUnmounted(() => {
  reset();
});
</script>

<style scoped>
.content-text {
  max-height: calc(100vh - 140px);
  overflow: auto;
  white-space: pre-wrap;
  word-break: break-word;
  margin: 0;
  font-size: 14px;
  line-height: 1.8;
  color: rgba(0, 0, 0, 0.88);
}

.html-frame {
  width: 100%;
  height: calc(100vh - 140px);
  border: 1px solid #f0f0f0;
  border-radius: 6px;
}

.pdf-frame {
  width: 100%;
  height: calc(100vh - 140px);
  border: none;
}

.image-wrap {
  display: flex;
  justify-content: center;
  align-items: center;
  max-height: calc(100vh - 140px);
  overflow: auto;
}

.image-preview {
  max-width: 100%;
  max-height: calc(100vh - 140px);
  object-fit: contain;
}

.audio-wrap {
  padding: 24px 0;
}

.preview-fallback {
  padding: 24px 0;
  text-align: center;
}

/* Word / Excel / PPTX 在线预览 */
.office-wrap {
  max-height: calc(100vh - 140px);
  overflow: auto;
}
.docx-container {
  background: #fff;
  border: 1px solid #f0f0f0;
  border-radius: 6px;
  padding: 16px;
  min-height: 200px;
}
.docx-container :deep(.docx-wrapper) {
  background: transparent;
  padding: 0;
}
.docx-container :deep(.docx-wrapper > section.docx) {
  box-shadow: none;
  margin-bottom: 12px;
}
.excel-wrap {
  max-height: calc(100vh - 140px);
  overflow: auto;
}
.excel-sheet-name {
  font-weight: 600;
  font-size: 14px;
  margin: 12px 0 6px;
}
.excel-note {
  font-size: 12px;
  color: #d48806;
  margin-bottom: 6px;
}
.excel-wrap :deep(table) {
  border-collapse: collapse;
  font-size: 13px;
}
.excel-wrap :deep(td) {
  border: 1px solid #e8e8e8;
  padding: 4px 8px;
  white-space: nowrap;
}
.pptx-container {
  min-height: 200px;
}
.pptx-container :deep(.pptx-preview-wrapper) {
  background: transparent !important;
}

/* Markdown 渲染样式 */
.md-content {
  max-height: calc(100vh - 140px);
  overflow: auto;
  font-size: 14px;
  line-height: 1.8;
  color: rgba(0, 0, 0, 0.88);
}
.md-content h1, .md-content h2, .md-content h3 { margin: 16px 0 8px; }
.md-content p { margin: 8px 0; }
.md-content pre {
  background: #f6f8fa;
  padding: 12px;
  border-radius: 6px;
  overflow: auto;
}
.md-content code { background: #f6f8fa; padding: 2px 4px; border-radius: 4px; }
.md-content pre code { padding: 0; background: none; }
.md-content table { border-collapse: collapse; margin: 8px 0; }
.md-content th, .md-content td { border: 1px solid #e8e8e8; padding: 6px 10px; }
.md-content img { max-width: 100%; }
</style>
