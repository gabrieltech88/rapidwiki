export interface NotificationItem {
    id: string;
    createdAt: string;
    subject: string;
    preview: string;
    isRead: boolean;
    canOpen: boolean;
}

export interface NotificationPage {
    items: NotificationItem[];
    unreadCount: number;
    hasNext: boolean;
}
