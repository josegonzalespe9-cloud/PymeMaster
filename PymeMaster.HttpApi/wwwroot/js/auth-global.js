const AuthManager = {
    checkAccess: function () {
        const userData = localStorage.getItem('usuario_data');
        const token = this.getCookie("AuthToken");

        console.log("🛡️ Revisando acceso...");

        if (!userData || !token || token === "undefined") {
            console.error("🚫 Acceso denegado.");
            if (!window.location.href.includes('login.html')) {
                window.location.href = 'login.html';
            }
            return null;
        }
        return JSON.parse(userData);
    },

    logout: function () {
        localStorage.removeItem('usuario_data');
        document.cookie = "AuthToken=; expires=Thu, 01 Jan 1970 00:00:00 UTC; path=/;";
        window.location.href = 'login.html';
    },

    initUI: function () {
        const user = this.checkAccess();
        if (!user) return;

        // 1. Aplicar Identidad Visual (NUEVO)
        this.applyBranding(user);

        // 2. Llenar Badges de Usuario
        const badgeIds = ['nombreUsuarioCajero', 'nombreUsuarioCRM', 'userBadge', 'nombreUsuario', 'nombreEmpresa'];
        badgeIds.forEach(id => {
            const el = document.getElementById(id);
            if (el) {
                if (id === 'nombreEmpresa') {
                    el.innerText = user.tenantNombre || 'Empresa';
                } else {
                    const icono = user.rol === 'Admin' ? '🛡️' : '👤';
                    el.innerHTML = `${icono} ${user.usuario || 'Usuario'}`;
                }
            }
        });

        if (user.rol === "Vendedor") this.restrictVendedorUI();
    },

    // --- SISTEMA DE PERSONALIZACIÓN DINÁMICA ---
    // --- DENTRO DE applyBranding (Sustituye esta parte) ---
    applyBranding: function (user) {
        console.log("🎨 Aplicando Branding para:", user.tenantNombre);

        // A. Color de Marca
        const color = user.tenantColorHex || "#00d4ff"; // Celeste por defecto
        document.documentElement.style.setProperty('--bs-info', color);

        const styleTag = document.getElementById('custom-branding-styles') || document.createElement('style');
        styleTag.id = 'custom-branding-styles';
        styleTag.innerHTML = `
            .border-info { border-color: ${color} !important; }
            .btn-info, .bg-info { background-color: ${color} !important; border-color: ${color} !important; }
            .text-info { color: ${color} !important; }
            .nav-link.active { background-color: ${color} !important; color: #000 !important; }
        `;
        if (!styleTag.parentNode) document.head.appendChild(styleTag);

        // B. Logo Sidebar (Con validación de ruta)
        const imgSidebar = document.getElementById('imgLogoSidebar');
        if (imgSidebar) {
            // Si la ruta no empieza con http o /, le agregamos el / para asegurar la raíz
            let rutaLogo = user.tenantLogoUrl || "assets/img/logo-godfirst.png";
            imgSidebar.src = rutaLogo;
            console.log("🖼️ Intentando cargar logo desde:", rutaLogo);
        }

        // C. Favicon
        if (user.tenantLogoUrl) {
            this.actualizarFavicon(user.tenantLogoUrl);
        }
    },

    actualizarFavicon: function (urlLogo) {
        let link = document.querySelector("link[rel*='icon']");
        if (!link) {
            link = document.createElement('link');
            link.rel = 'shortcut icon';
            document.head.appendChild(link);
        }
        link.href = urlLogo;
    },

    restrictVendedorUI: function () {
        const sensitive = [
            document.querySelector('a[href="clientes.html"]'),
            document.getElementById('graficoRentabilidad')?.closest('.col-md-4'),
            ...document.querySelectorAll('.btn-outline-danger')
        ];
        sensitive.forEach(el => { if (el) el.remove(); });
    },

    getCookie: function (name) {
        const nameEQ = name + "=";
        const ca = document.cookie.split(';');
        for (let i = 0; i < ca.length; i++) {
            let c = ca[i];
            while (c.charAt(0) == ' ') c = c.substring(1, c.length);
            if (c.indexOf(nameEQ) == 0) return c.substring(nameEQ.length, c.length);
        }
        return null;
    }
};

// --- INICIALIZACIÓN ---
document.addEventListener('DOMContentLoaded', () => {
    AuthManager.initUI();
});