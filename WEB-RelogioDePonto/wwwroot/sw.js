self.addEventListener('install', function (event) {
    console.log('Service Worker instalado.');
    self.skipWaiting();
});

self.addEventListener('activate', function (event) {
    console.log('Service Worker ativo.');
    event.waitUntil(
        self.clients.claim()
    );
});

self.addEventListener('push', function (event) {
    let data = {};

    if (event.data) {
        try {
            data = event.data.json();
        } catch (e) {
            data = {
                title: 'Relógio de Ponto',
                body: event.data.text()
            };
        }
    }

    const title = data.title || 'Relógio de Ponto';

    const options = {
        body: data.body || 'Ainda não picou o ponto. Por favor, pique o ponto.',
        icon: 'https://placehold.co/192x192/007bff/ffffff?text=Ponto',
        badge: 'https://placehold.co/96x96/007bff/ffffff?text=P',
        tag: 'ponto-notificacao',
        requireInteraction: true,
        renotify: true
    };

    event.waitUntil(
        self.registration.showNotification(title, options)
    );
});

self.addEventListener('notificationclick', function (event) {
    event.notification.close();
    event.waitUntil(
        clients.openWindow('/')
    );
});