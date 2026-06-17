/**
 * Sistema de Ativação Automática de Notificações Push PWA
 * Relógio de Ponto - WEB_RelogioDePonto
 */
(async function () {
    // 1. SEGURANÇA: Só executa se o utilizador estiver autenticado (procura o botão/link de logout no layout)
    const utilizadorEstaLogado = document.querySelector('a[href*="Logout"]') ||
        document.querySelector('form[action*="Logout"]') ||
        document.querySelector('button[formaction*="Logout"]') ||
        document.querySelector('.nav-link-logout');

    if (!utilizadorEstaLogado) {
        console.info('[Push] Utilizador não autenticado. Sincronização de token abortada.');
        return;
    }

    // 2. Verificação de compatibilidade do ecossistema no browser do utilizador
    if (!('serviceWorker' in navigator) || !('PushManager' in window)) {
        console.warn('[Push] Notificações Push não são suportadas neste navegador.');
        return;
    }

    try {
        // 3. Aguarda que o Service Worker esteja registado e totalmente pronto
        const reg = await navigator.serviceWorker.ready;

        // 4. Verifica se este navegador já tem uma subscrição ativa na gateway
        const existingSub = await reg.pushManager.getSubscription();
        if (existingSub) {
            // Se já existe, sincroniza preventivamente com o servidor C#
            await saveSubscription(existingSub);
            return;
        }

        // 5. Se o utilizador bloqueou as notificações nas definições do browser, interrompe
        if (Notification.permission === 'denied') {
            console.warn('[Push] O utilizador bloqueou as notificações nas definições do navegador.');
            return;
        }

        // 6. Dispara o pop-up nativo do browser a pedir permissão ao colaborador
        const permission = await Notification.requestPermission();
        if (permission !== 'granted') {
            console.info('[Push] O utilizador recusou dar permissão para notificações.');
            return;
        }

        // 7. Captura a chave pública VAPID injetada na Meta Tag do Head HTML
        const publicKeyMeta = document.querySelector('meta[name="vapid-public-key"]');
        if (!publicKeyMeta || !publicKeyMeta.content) {
            console.error('[Push] Erro crítico: Meta tag "vapid-public-key" não foi encontrada no layout HTML.');
            return;
        }

        // 8. Gera o Token de subscrição único para este dispositivo
        const subscription = await reg.pushManager.subscribe({
            userVisibleOnly: true,
            applicationServerKey: urlBase64ToUint8Array(publicKeyMeta.content)
        });

        // 9. Envia o token gerado para a Base de Dados via C#
        await saveSubscription(subscription);

    } catch (err) {
        console.error('[Push] Erro crítico ao inicializar o ecossistema de notificações:', err);
    }
})();

/**
 * Envia as credenciais de encriptação obtidas para o endpoint do NotificationsController
 */
async function saveSubscription(subscription) {
    try {
        const data = subscription.toJSON();

        // Faz a chamada Ajax POST segura para o endpoint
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
            let erroTexto = 'Erro desconhecido devolvido pelo servidor.';
            try {
                const erroServidor = await response.json();
                erroTexto = erroServidor.erro || erroTexto;
            } catch {
                erroTexto = `Status Código: ${response.status}`;
            }
            throw new Error(erroTexto);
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