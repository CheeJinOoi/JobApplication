// Lightweight AJAX helpers and UI behaviors

// Fetch helpers
window.ajaxGet = async function(url){
  const res = await fetch(url, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
  if(!res.ok) throw new Error('GET ' + url + ' failed');
  return res.headers.get('content-type')?.includes('application/json') ? res.json() : res.text();
};
window.ajaxPost = async function(url, data){
  const body = data instanceof FormData ? data : JSON.stringify(data||{});
  const headers = { 'X-Requested-With': 'XMLHttpRequest' };
  if(!(data instanceof FormData)) headers['Content-Type'] = 'application/json';
  const res = await fetch(url, { method:'POST', headers, body });
  if(!res.ok) throw new Error('POST ' + url + ' failed');
  return res.headers.get('content-type')?.includes('application/json') ? res.json() : res.text();
};

// Initiate GET request (AJAX-supported)
$(document).on('click', '[data-get]', e => {
    e.preventDefault();
    const url = e.currentTarget.dataset.get;
    location = url || location;
});

// Initiate POST request (AJAX-supported)
$(document).on('click', '[data-post]', e => {
    e.preventDefault();
    const url = e.currentTarget.dataset.post;
    const f = $('<form>').appendTo(document.body)[0];
    f.method = 'post';
    f.action = url || location;
    f.submit();
});

// Trim input
$(document).on('change','[data-trim]', e => { e.target.value = e.target.value.trim(); });

// Auto uppercase
$(document).on('input','[data-upper]', e => {
    const a = e.target.selectionStart;
    const b = e.target.selectionEnd;
    e.target.value = e.target.value.toUpperCase();
    e.target.setSelectionRange(a, b);
});

// RESET form
$(document).on('click','[type=reset]', e => { e.preventDefault(); location = location; });

// Check/uncheck helpers
$(document).on('click','[data-check]', e => { e.preventDefault(); const name = e.currentTarget.dataset.check; $(`[name=${name}]`).prop('checked', true); });
$(document).on('click','[data-uncheck]', e => { e.preventDefault(); const name = e.currentTarget.dataset.uncheck; $(`[name=${name}]`).prop('checked', false); });

// Row checkable (AJAX-supported)
$(document).on('click', '[data-checkable]', e => {
    if ($(e.target).is(':input,a,button')) return;
    $(e.currentTarget).find(':checkbox').prop('checked', (i, v) => !v);
});

// Photo preview
$(document).on('change','.upload input', e => {
    const f = e.target.files[0];
    const img = $(e.target).siblings('img')[0];
    if(!img) return;
    img.dataset.src ??= img.src;
    if (f && f.type.startsWith('image/')) {
        img.onload = () => URL.revokeObjectURL(img.src);
        img.src = URL.createObjectURL(f);
    } else {
        img.src = img.dataset.src; e.target.value = '';
    }
    $(e.target).valid?.();
});
