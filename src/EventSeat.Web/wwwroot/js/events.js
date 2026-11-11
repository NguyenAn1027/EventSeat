(() => {
 const form = document.getElementById('event-search');
 if (!form) return;
 const results = document.getElementById('event-results');
 const status = document.getElementById('search-status');
 let active;
 form.addEventListener('submit', async (event) => {
  event.preventDefault(); active?.abort();
  const request = new AbortController(); active = request;
  const params = new URLSearchParams(new FormData(form));
  status.textContent = 'Đang tìm sự kiện…'; results.setAttribute('aria-busy', 'true');
  try {
   const response = await fetch(`${form.dataset.searchUrl}?${params}`, { signal: request.signal });
   if (!response.ok) throw new Error('Search failed');
   const html = await response.text(); if (request !== active) return;
   // Same-origin, Razor-encoded partial only. Never insert arbitrary user HTML.
   results.innerHTML = html;
   status.textContent = `Đã tìm thấy ${results.querySelectorAll('.event-card').length} sự kiện trên trang này.`;
   history.replaceState(null, '', `${form.action}?${params}`);
  } catch (error) {
   if (error.name !== 'AbortError' && request === active) status.textContent = 'Chưa tải được kết quả. Kiểm tra kết nối và thử lại.';
  } finally { if (request === active) results.removeAttribute('aria-busy'); }
 });
})();
