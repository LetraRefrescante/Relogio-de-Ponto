(async function () {
    if (!('serviceWorker' in navigator) || !('PushManager' in window)) {
        console.warn('[Push] Notificações Push não são suportadas neste navegador.');
        return;
    }

    try {
        const reg = await navigator.serviceWorker.register('/service-worker.js');

        const existingSub = await reg.pushManager.getSubscription();
        if (existingSub) {
            await saveSubscription(existingSub);
            return;
        }

        if (Notification.permission === 'denied') {
            console.warn('[Push] O utilizador bloqueou as notificações anteriormente.');
            return;
        }

        const permission = await Notification.requestPermission();
        if (permission !== 'granted') {
            console.info('[Push] O utilizador recusou dar permissão para notificações.');
            return;
        }

        const publicKeyMeta = document.querySelector('meta[name="vapid-public-key"]');
        if (!publicKeyMeta || !publicKeyMeta.content) {
            console.error('[Push] Meta tag "vapid-public-key" inválida ou não encontrada no HTML.');
            return;
        }

        const subscription = await reg.pushManager.subscribe({
            userVisibleOnly: true,
            applicationServerKey: urlBase64ToUint8Array(publicKeyMeta.content)
        });

        await saveSubscription(subscription);

    } catch (err) {
        console.error('[Push] Erro crítico ao inicializar o ecossistema de notificações:', err);
    }
})();

async function saveSubscription(subscription) {
    try {
        const data = subscription.toJSON();

        const response = await fetch('/GuardarSubscricaoPush', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify({
                endpoint: data.endpoint,
                keys: {
                    p256dh: data.keys?.p256dh ?? '',
                    auth: data.keys?.auth ?? ''
                }
            })
        });

        if (!response.ok) {
            const erroServidor = await response.json();
            throw new Error(erroServidor.erro || 'Erro desconhecido devolvido pelo servidor.');
        }

        const resultado = await response.json();

        if (resultado.ok) {
            console.log('[Push] Token de subscrição guardado/sincronizado na BD com sucesso.');
        } else {
            console.warn('[Push] O servidor recusou o registo da subscrição:', resultado.erro);
        }

    } catch (error) {
        console.error('[Push] Erro ao sincronizar as credenciais com o servidor C#:', error.message);
    }
}

function urlBase64ToUint8Array(base64String) {
    const padding = '='.repeat((4 - base64String.length % 4) % 4);
    const base64 = (base64String + padding).replace(/-/g, '+').replace(/_/g, '/');
    const rawData = atob(base64);
    return Uint8Array.from([...rawData].map(c => c.charCodeAt(0)));
}