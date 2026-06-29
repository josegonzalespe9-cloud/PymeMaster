# 📄 PymeMaster: Especificaciones del SaaS Modular (Perú 2026)

---

## 1. Arquitectura Base y Backend (.NET)

El motor de PymeMaster se mantiene como un tanque empresarial centralizado en la nube utilizando C# con .NET (ASP.NET Core Web API) y SQL Server / PostgreSQL con Entity Framework Core. Su responsabilidad es puramente el procesamiento de datos, la seguridad y la comunicación externa.

### 🛠️ Flujo de Facturación Electrónica mediante PSE
Para eliminar el 80% de los errores críticos de soporte nocturno, se delega la gestión directa con la SUNAT a la API de un Proveedor de Servicios Electrónicos (PSE) local.
* **Acción del Backend:** Recibe los datos de la venta desde el Frontend en un formato de datos limpio.
* **Petición HTTP (HttpClient):** El backend dispara un JSON estructurado hacia los servidores del PSE con los datos obligatorios (RUC/DNI, detalles del producto, IGV, totales).
* **Manejo de Contingencias:** Si el PSE tarda en responder o hay intermitencia de red, la venta se guarda localmente en la base de datos con el estado "Pendiente de Envío". Esto permite que la cajera del minimarket siga atendiendo sin detener la cola física del negocio.
* **Recomendación de Ingeniería:** Implementar un **Background Service (Worker Service)** nativo utilizando `IHostedService` en .NET. Este servicio revisará periódicamente la base de datos para reintentar el envío automático de comprobantes pendientes apenas vuelva la conectividad, automatizando el soporte al 100%.

### 🛡️ Código de Trastienda con Manejo de Errores Blindado
Cada endpoint crítico de la API de .NET (Sesión, Listar, Guardar, Ventas) se implementa bajo una política estricta de cero pantallas azules. Si una consulta o un servicio externo falla, el sistema debe responder de manera controlada devolviendo un objeto JSON con el detalle del error, evitando que el script se congele o se detenga la aplicación en producción.

---

## 2. Frontend Modular e Interactivo (React / Angular)

La interfaz de usuario migra hacia un framework moderno de componentes para transformarse en una Single Page Application (SPA) de velocidad extrema, asegurando que las pantallas reaccionen en milisegundos sin parpadeos ni recargas de página completas.

### 🗂️ Estructura Visual de Pantallas del Cliente
El Frontend se divide estrictamente en cuatro secciones modulares independientes para facilitar el mantenimiento y la detección rápida de errores:
* **Sección 1: Control de Sesión (Seguridad):** Pantalla de Login seguro mediante tokens JWT. Restringe los accesos del sistema según el rol asignado (Administrador vs. Cajero) para auditar quién realiza cada operación en caja.
* **Sección 2: Listar (El Mapa del Negocio):** Tabla interactiva de alta velocidad que muestra el inventario actual de productos. Implementa alertas visuales inmediatas cuando el stock se encuentra por debajo del límite mínimo configurado.
* **Sección 3: Guardar/Editar (Almacén Digital):** Formulario limpio para registrar nuevos productos o editar el stock existente cuando llegan los camiones de los proveedores.
* **Sección 4: Perfil:** Configuración general de los datos del establecimiento comercial y gestión de usuarios asignados.

### ⚡ Sincronización Multi-Punto de Venta en Tiempo Real (Evitación de Errores)
El sistema está diseñado para blindar el stock unificando los canales de venta físicos y digitales bajo el siguiente flujo milimétrico:
1. **Venta en Tienda Física:** La cajera procesa un producto en la pantalla POS (React). La orden viaja al Cerebro Central (.NET), el cual descuenta el stock de inmediato en la Base de Datos centralizada.
2. **Actualización del Canal Digital:** Al pasar el stock a $0$, cualquier consulta posterior desde el catálogo web para clientes o repartos por WhatsApp leerá el nuevo estado de la base de datos en tiempo real.
3. **Bloqueo Visual:** La interfaz del catálogo web del cliente cambia automáticamente el botón de "Comprar" por una etiqueta ploma de "Agotado" en milisegundos, previniendo sobreventas o cobros por Yape/Plin erróneos.
* **Recomendación de Ingeniería:** Utilizar **React con Vite** en el frontend por su velocidad extrema y acoplarlo con **SignalR** en .NET para manejar la comunicación bidireccional por WebSockets en tiempo real.

### 🧼 Seguridad en la Interfaz (Validaciones del Modal)
Para blindar el Frontend contra excepciones comunes del navegador como los errores de tipo *Cannot read property of undefined*, todas las ventanas emergentes o formularios interactivos implementan verificaciones lógicas estrictas del tipo `if (miModal)` antes de intentar renderizar o manipular elementos del DOM que podrían no haberse cargado a tiempo.

---

## 3. Panel del Super Administrador (SaaS Admin Core)

Esta sección es de uso exclusivo para el desarrollador (tú como dueño del SaaS) para gestionar el negocio global, controlar los accesos y automatizar el negocio desde una ruta interna protegida (`/super-admin`) bajo la misma URL principal de la aplicación.

### 🎛️ Funcionalidades del Panel:
* **Dashboard de Control Global:** Tarjetas informativas para visualizar el total de empresas registradas (Tenants), ingresos recurrentes mensuales (MRR) y consumo de la API del PSE.
* **Registro Automatizado de Clientes (Tenants):** Formulario para dar de alta nuevas empresas ingresando RUC, Razón Social y correo del administrador del local, aislando sus datos automáticamente en la trastienda.
* **Selector de Nichos Dinámico (Activador de Funciones - Feature Toggle):** Panel de interruptores (*switches*) para encender o apagar las pantallas del cliente en React según el rubro comercial contratado en San Miguel:
  * *Switch:* Habilitar POS y Control de Inventario (Versión Minimarket / Bodegas Gourmet).
  * *Switch:* Habilitar Croquis y Gestión de Mesas (Versión Restaurantes / Cafeterías).
  * *Switch:* Habilitar Calendario y Citas (Versión Spas / Centros Estéticos).
* **Control de Bloqueos:** Capacidad de suspender las credenciales de acceso de forma inmediata por falta de pago de la mensualidad.

### 🛡️ Seguridad Crítica en Trastienda (.NET):
* **Middleware de Roles:** El backend de .NET implementará un filtro estricto de seguridad. Los endpoints de esta sección solo responderán si el token JWT del usuario contiene explícitamente el rol `SuperAdmin`. Cualquier otro intento de consulta externa devolverá un error *403 Forbidden*.
* **Recomendación de Ingeniería:** En el frontend de React, implementar un *Guard de Rutas* estricto para que si el rol no coincide, ni siquiera se descargue el componente en el navegador (redirección a un 404 falso). En el backend, usar la estrategia de **Shared Database, Isolated Schema** mediante filtros globales por `TenantId` en EF Core para aislar de forma infalible la información de cada negocio.

---

## 4. Protocolo de Rastreo y Diagnóstico de Errores (Telemetry & Logging)

Estrategia para identificar, aislar y resolver fallos en producción de forma remota y eficiente en tus horas libres, simulando el entorno con pestañas normales e incógnito en paralelo dentro de Project IDX.

### 📊 Registro de Logs Centralizado (Backend)
Cada bloque try-catch capturará las excepciones de forma obligatoria dentro de la tabla `Sistema_Logs`:
* **Fecha_Hora:** Momento exacto del suceso.
* **Tenant_Id:** RUC de la empresa afectada.
* **Componente:** Controlador o endpoint de .NET (ej: `VentasController`).
* **Mensaje_Mensurable:** Detalle técnico del error (`ex.Message`).
* **Linea_Codigo:** Traza completa del error (`ex.StackTrace`) para ubicar la línea exacta a corregir en Project IDX.

### 🌐 Monitoreo en el Frontend (React / Angular)
* **Interceptores HTTP:** Filtro global en las peticiones que capture los códigos de respuesta del servidor (400, 401, 403, 500). Si ocurre un error interno 500, el sistema disparará un modal de contingencia ocultando los detalles técnicos complejos al usuario por seguridad.
* **Recomendación de Ingeniería:** No satures la base de datos relacional de producción con strings de logs. Utiliza **Serilog** en .NET configurado con un sumidero asíncrono (*Sink*) hacia un servicio externo gratuito como *Logtail* o *Axiom*, manteniendo el rendimiento del Core intacto.

---

## 5. Estrategia de Hosting Low-Cost y Escalabilidad Financiera

Política de gasto mínimo absoluto: la infraestructura tecnológica del SaaS debe autofinanciarse y crecer únicamente cuando existan ingresos por ventas reales de clientes en el distrito.

### 🛑 Fase de Arranque (Costo S/ 0.00)
* **Hosting del Backend y Frontend:** Uso de las capas gratuitas de Render, Railway o similares para despliegues de prueba conectados de forma automatizada desde repositorios privados de GitHub.
* **Base de Datos:** Almacenamiento en entornos gratuitos en la nube (Supabase / Neon PostgreSQL) para pruebas de carga y simulación de concurrencia a costo cero.
* **Recomendación de Ingeniería:** Como las instancias gratuitas de Render/Railway se duermen tras 15 minutos de inactividad, se recomienda usar **UptimeRobot** (gratuito) para enviar un `PING` HTTP automático a la API cada 10 minutos. Esto mantendrá los contenedores despiertos durante tus horas de demostración comercial con clientes en San Miguel.

### 📈 Escalabilidad por Clientes (Bootstrap)
* **Fase 1 (Desarrollo):** Costo S/ 0.00 usando Project IDX y servidores gratuitos.
* **Fase 2 (Primer Cliente Real):** Apenas una pyme pague la primera mensualidad, se toman aprox. $7 mensuales de ese dinero para mejorar al plan básico de pago del servidor (Plan Hobby). El servidor ya nunca se duerme y la velocidad se optimiza. El cliente absorbe el 100% del costo operativo.
* **Fase 3 (Expansión con 5+ Clientes):** Con un flujo de caja mayor, se migra a un servidor VPS dedicado económico (DigitalOcean / Vultr) de $20 a $30 mensuales para soportar todo el volumen del distrito manteniendo un margen de ganancia neta altísimo.

### 🟢 Actualizaciones Sin Tiempo de Inactividad (Zero Downtime)
Los parches de código corregidos en Project IDX se envían con `git push` a GitHub. El servidor en la nube toma el cambio de forma automática e instancia la nueva versión en un contenedor aislado secundario. El tráfico de los comercios activos solo se redirige cuando la nueva versión está lista, garantizando un impacto del 0% en las ventas en vivo.

---

## 6. Plan de Soporte y Salud Mental para el Desarrollador

Como avanzarás con este proyecto en tu tiempo libre mientras mantienes tu empleo principal, el software se diseña bajo una política de auto-gestión extrema para evitar interrumpir tu jornada laboral diaria:
* **Mensajes Guía en Pantalla:** Si ocurre un fallo local (como la desconexión del cable USB de la ticketera térmica), el sistema no crashea; muestra un modal instructivo amigable para que el usuario solucione el problema técnico por su cuenta.
* **Soporte Asíncrono de 1 Minuto:** Creación de micro-videotutoriales específicos para las tareas del día a día (ej. cómo hacer un cierre de caja, cómo registrar un producto). Ante cualquier duda operativa del cliente, la respuesta se automatiza enviando el enlace corto al video explicativo.
* **Contrato de Alquiler del Software (SaaS):** Las condiciones del servicio estipulan claramente que el soporte técnico para consultas operativas se realiza en un horario específico programado fuera de tu jornada laboral, reservando los canales automáticos únicamente para incidencias críticas de disponibilidad del servidor.

---

## 📌 Próximos Requerimientos Registrados en Memoria (Por implementar al retomar)

1. **Bloqueo de Dashboard por Turno:** Al iniciar sesión, el módulo de Dashboard cargará vacío. En el centro se mostrará un modal/tarjeta para **"Abrir Turno"** ingresando el efectivo inicial, vinculándolo directamente al usuario logueado.
2. **Botón de Cierre de Turno (Arqueo de Caja):** Bloqueará las operaciones de venta del usuario actual, calculará el efectivo teórico esperado (Monto Inicial + Ventas en Efectivo) y generará un reporte comparativo obligatorio (Arqueo) para el cuadre antes de liberar la caja.
3. **Módulo de Reportes Detallados:** Incorporación de un nuevo acceso en el menú lateral izquierdo que desglose las ventas diarias de manera detallada y analítica.
4. **Selector de Temas Dinámico:** Botón desplegable en la interfaz para cambiar el tema visual del sistema entre tres opciones: **Claro, Oscuro y Azul**.
5. **Rendimiento Semanal Amigable:** Reestructurar el gráfico de rendimiento semanal para cambiar el formato de línea por uno de **Barras** (Chart.js) o una alternativa visual más intuitiva y amigable para el comerciante.