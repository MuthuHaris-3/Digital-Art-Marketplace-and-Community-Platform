// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Theme Toggle Logic
async function toggleTheme() {
    const body = document.body;
    const isLight = body.classList.toggle('light-theme');
    const newTheme = isLight ? 'light' : 'dark';

    // 1. Local Storage
    localStorage.setItem('theme', newTheme);

    // 2. UI Update
    updateThemeUI(isLight);

    // 3. Backend Sync
    try {
        await fetch('/Profile/ToggleTheme', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' }
        });
    } catch (e) {
        console.warn('Theme backend sync failed (user might not be logged in)', e);
    }
}

function updateThemeUI(isLight) {
    // Update Nav Dropdown text if it exists
    const navThemeBtn = document.getElementById('navThemeToggle');
    if (navThemeBtn) {
        navThemeBtn.innerText = isLight ? 'Theme: Light' : 'Theme: Dark';
    }

    // Update Profile Menu text if it exists (for mobile/profile page)
    const profileThemeBtn = document.getElementById('themeToggle');
    if (profileThemeBtn) {
        profileThemeBtn.innerText = isLight ? 'Theme: Light' : 'Theme: Dark';
    }
}

// Apply theme on load
(function () {
    const savedTheme = localStorage.getItem('theme');
    if (savedTheme === 'light') {
        document.body.classList.add('light-theme');
    }
    // Update UI after DOM load
    document.addEventListener('DOMContentLoaded', () => {
        updateThemeUI(savedTheme === 'light');

        // Bind events if needed (though onclick is used in HTML)
        const navThemeBtn = document.getElementById('navThemeToggle');
        if (navThemeBtn && !navThemeBtn.onclick) {
            navThemeBtn.onclick = toggleTheme;
        }
    });
})();

async function downloadFile(url, title) {
    try {
        const response = await fetch(url);
        const blob = await response.blob();
        const blobUrl = window.URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.style.display = 'none';
        a.href = blobUrl;

        // Generate filename based on title and original extension
        const extension = url.split('.').pop().split(/\#|\?/)[0] || 'file';
        const safeTitle = title.replace(/[^a-z0-9]/gi, '_').toLowerCase();
        a.download = `${safeTitle}.${extension}`;

        document.body.appendChild(a);
        a.click();
        window.URL.revokeObjectURL(blobUrl);
        document.body.removeChild(a);
    } catch (error) {
        console.error('Download failed:', error);
        // Fallback to simple link if fetch fails (e.g. CORS)
        const a = document.createElement('a');
        a.href = url;
        a.download = title;
        a.target = '_blank';
        a.click();
    }
}
