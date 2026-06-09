const CACHE_NAME = 'ponto-v1';
const ASSETS = [
    '/',
    '/css/site.css',
    '/js/site.js',
    '/lib/bootstrap/dist/css/bootstrap.min.css'
];

// 1. Instalação: Guarda os ficheiros básicos na memória do telemóvel/browser
self.addEventListener('install', event => {
    event.waitUntil(
        caches.open(CACHE_NAME).then(cache => {
            return cache.addAll(ASSETS);
        })
    );
});

// 2. Ativação: Limpa lixo de versões antigas do site
self.addEventListener('activate', event => {
    event.waitUntil(
        caches.keys().then(keys => {
            return Promise.all(
                keys.filter(key => key !== CACHE_NAME).map(key => caches.delete(key))
            );
        })
    );
});

// 3. Interceção: Permite que a estrutura básica abra mais rápido (ou offline)
self.addEventListener('fetch', event => {
    // CORREÇÃO: Ignorar páginas do Identity (Login, Logout), rotas POST e pedidos de navegação direta
    if (
        event.request.mode === 'navigate' ||
        event.request.method !== 'GET' ||
        event.request.url.includes('/Identity/') ||
        event.request.url.includes('/Account/')
    ) {
        return; // Deixa o browser processar normalmente pela rede, sem interferência da cache
    }

    event.respondWith(
        caches.match(event.request).then(cachedResponse => {
            return cachedResponse || fetch(event.request).catch(() => {
                // Se a rede falhar e for um ficheiro estático, evita que o erro quebre o site
                return new Response('Erro de rede offline', { status: 404 });
            });
        })
    );
});

// ======================================================================
// 4. SINAL DE PUSH: Ouve o servidor C# e mostra a notificação no telemóvel
// ======================================================================
self.addEventListener('push', event => {
    let data = { title: 'Relógio de Ponto', body: 'Está na hora de picar o ponto!' };

    // Se o C# enviar texto/json personalizado, nós extraímos aqui
    if (event.data) {
        try {
            data = event.data.json();
        } catch (e) {
            data.body = event.data.text();
        }
    }

    const options = {
        body: data.body,
        icon: 'https://placehold.co/192x192/007bff/ffffff?text=Ponto', // Ícone da notificação
        badge: 'https://placehold.co/72x72/007bff/ffffff?text=P',     // Ícone na barra de estado do telemóvel
        vibrate: [200, 100, 200],                                      // Faz o telemóvel vibrar
        data: {
            url: '/' // Página que vai abrir ao clicar (Raiz do site)
        }
    };

    event.waitUntil(
        self.registration.showNotification(data.title, options)
    );
});

// 5. CLIQUE NA NOTIFICAÇÃO: Abre o site automaticamente quando o utilizador toca no aviso
self.addEventListener('notificationclick', event => {
    event.notification.close(); // Fecha o balão da notificação

    event.waitUntil(
        clients.matchAll({ type: 'window', includeUncontrolled: true }).then(windowClients => {
            // Se o site já estiver aberto em alguma aba, foca nela
            for (let i = 0; i < windowClients.length; i++) {
                let client = windowClients[i];
                if (client.url === event.notification.data.url && 'focus' in client) {
                    return client.focus();
                }
            }
            // Se o site estiver fechado, abre uma nova janela
            if (clients.openWindow) {
                return clients.openWindow(event.notification.data.url);
            }
        })
    );
});