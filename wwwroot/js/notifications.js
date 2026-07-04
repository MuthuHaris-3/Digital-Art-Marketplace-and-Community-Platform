document.addEventListener('DOMContentLoaded', () => {
    // Initial fetch for navbar badge
    updateNotificationCount();
    updateMessageCount();

    // Set up poller for navbar badge (every 30 seconds)
    setInterval(() => {
        updateNotificationCount();
        updateMessageCount();
    }, 30000);

    // If we are on the notifications page, initialize follow buttons
    if (window.location.pathname.toLowerCase().includes('/notification')) {
        initializeSuggestionButtons();
        if (typeof initializeAdminAlerts === 'function') {
            initializeAdminAlerts();
        }
    }
});

async function updateNotificationCount() {
    try {
        const response = await fetch('/Notification/GetUnreadCount');
        const data = await response.json();
        const badge = document.getElementById('nav-notification-count');

        if (badge && data.success && data.count > 0) {
            badge.textContent = data.count > 99 ? '99+' : data.count;
            badge.style.display = 'flex';
        } else if (badge) {
            badge.style.display = 'none';
        }
    } catch (error) {
        console.error('Error fetching notification count:', error);
    }
}

async function updateMessageCount() {
    try {
        const response = await fetch('/Message/GetTotalUnreadCount');
        const data = await response.json();
        const badge = document.getElementById('nav-message-count');

        if (badge && data.success && data.count > 0) {
            badge.textContent = data.count > 99 ? '99+' : data.count;
            badge.style.display = 'flex';
        } else if (badge) {
            badge.style.display = 'none';
        }
    } catch (error) {
        console.error('Error fetching message count:', error);
    }
}



function initializeSuggestionButtons() {
    const buttons = document.querySelectorAll('.follow-btn');
    buttons.forEach(btn => {
        btn.addEventListener('click', async (e) => {
            e.preventDefault();
            e.stopPropagation();

            const userId = btn.getAttribute('data-user-id');
            const originalText = btn.textContent;
            btn.disabled = true;
            btn.textContent = '...';

            try {
                // Reuse ProfileController.ToggleFollow logic
                const response = await fetch('/Profile/ToggleFollow', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                    body: `targetUserId=${userId}`
                });

                const data = await response.json();
                if (data.success) {
                    btn.textContent = data.isFollowing ? 'Following' : 'Follow';
                    btn.style.background = data.isFollowing ? 'var(--bg-card-hover)' : 'var(--accent-color)';
                    btn.style.color = data.isFollowing ? 'var(--text-primary)' : 'white';
                } else {
                    btn.textContent = originalText;
                }
            } catch (error) {
                btn.textContent = originalText;
            } finally {
                btn.disabled = false;
            }
        });
    });
}

// Initialize Admin System Alert Links
function initializeAdminAlerts() {
    const alertLinks = document.querySelectorAll('.admin-new-user-alert');
    alertLinks.forEach(link => {
        link.addEventListener('click', async (e) => {
            e.preventDefault();
            
            const notificationId = link.getAttribute('data-notification-id');
            const targetUserId = link.getAttribute('data-user-id');
            const targetName = encodeURIComponent(link.getAttribute('data-target-name') || '');
            const card = link.closest('.notification-item-card');
            const statusContainer = card.querySelector('.user-status-container');
            
            // Mark as read visually
            card.classList.remove('unread-admin-item');
            card.classList.remove('unread-highlight');
            const unreadDot = card.querySelector('.unread-dot');
            if (unreadDot) {
                unreadDot.remove();
            }
            
            // Mark as read in backend
            if (notificationId) {
                const formData = new FormData();
                formData.append('id', notificationId);
                fetch('/Notification/MarkSingleReadApi', {
                    method: 'POST',
                    body: formData
                }).catch(err => console.error('Error marking as read:', err));
            }
            
            // Toggle or fetch user status
            if (statusContainer) {
                if (statusContainer.style.display === 'block') {
                    statusContainer.style.display = 'none';
                    return;
                }
                
                statusContainer.style.display = 'block';
                statusContainer.innerHTML = '<div class="text-center py-2"><small style="color:var(--text-secondary);">Loading status...</small></div>';
                
                try {
                    const response = await fetch(`/Notification/GetUserStatus?targetUserId=${targetUserId}&targetName=${targetName}`);
                    const json = await response.json();
                    
                    if (json.success && json.data) {
                        const d = json.data;
                        const statusColor = d.isActive ? 'var(--safe-green, #00ff88)' : 'var(--danger-red, #ff3366)';
                        const statusText = d.isActive ? 'ACTIVE' : 'SUSPENDED';
                        
                        statusContainer.innerHTML = `
                            <div class="d-flex justify-content-between align-items-start px-1">
                                <div>
                                    <h6 style="color: #fff; font-size: 13px; margin-bottom: 2px;">${d.userName}</h6>
                                    <div style="color: var(--text-secondary); font-size: 11px;">${d.email}</div>
                                </div>
                                <div class="text-end">
                                    <div style="font-size: 10px; font-weight: bold; color: ${statusColor};">
                                        <span style="display:inline-block; width:6px; height:6px; border-radius:50%; background:${statusColor}; margin-right:4px;"></span>
                                        ${statusText}
                                    </div>
                                    <div style="color: var(--text-secondary); font-size: 10px; margin-top:2px;">Joined: ${d.createdAt}</div>
                                </div>
                            </div>
                            <div class="mt-2 text-end px-1 pb-1">
                                <a href="/Profile/Index?userId=${targetUserId}" class="btn btn-sm" style="background: rgba(0, 210, 255, 0.1); color: #00d2ff; border: 1px solid rgba(0, 210, 255, 0.3); font-size: 11px; padding: 3px 12px; margin-top: 4px;">Go to Profile</a>
                            </div>
                        `;
                    } else {
                        statusContainer.innerHTML = '<div class="text-center py-2"><small style="color:var(--danger-red, #ff3366);">Failed to load user status.</small></div>';
                    }
                } catch (error) {
                    statusContainer.innerHTML = '<div class="text-center py-2"><small style="color:var(--danger-red, #ff3366);">Error loading user status.</small></div>';
                    console.error('Error fetching user status:', error);
                }
            }
        });
    });
}
