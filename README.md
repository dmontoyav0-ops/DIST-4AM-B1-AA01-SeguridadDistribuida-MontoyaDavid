# AA01 - Sistema distribuido de autenticacion y seguridad

**Estudiante:** David Montoya  
**Carrera:** Desarrollo de Software  
**Asignatura:** Aplicaciones Distribuidas  
**Actividad:** AA01 - Sistema distribuido de autenticacion y seguridad

> Este README documenta el proyecto de desarrollo local. Antes de publicarlo, verificar nombres reales de carpetas, proyectos, variables de configuracion y migraciones.

## 1. Descripcion

Solucion de tres microservicios ASP.NET Core Web API (.NET 10) con persistencia SQL Server separada, ASP.NET Core Identity, JWT, inicio de sesion Google, recuperacion de contrasenas y notificaciones SMTP.

No se utilizan bases de datos compartidas entre las APIs. La comunicacion entre servicios se realiza mediante HTTP/JSON y `IHttpClientFactory`.

## 2. Arquitectura

![Diagrama de arquitectura](docs/arquitectura.svg)

| Servicio | Direccion de desarrollo | Base de datos | Responsabilidad |
|---|---|---|---|
| Auth.Api | `https://localhost:7101` | `AuthDB` | Registro, login, Identity, roles, JWT, Google y recuperacion |
| Usuarios.Api | `https://localhost:7242` | `UsuariosDB` | Perfiles y consulta/actualizacion del usuario autenticado |
| Notificaciones.Api | `https://localhost:7022` | `NotificacionesDB` | Envio SMTP con control de acceso de servicio y registro de envios |

Los puertos proceden de la configuracion local utilizada durante las pruebas y pueden modificarse desde `launchSettings.json`.

## 3. Tecnologias

- ASP.NET Core Web API con .NET 10 y C#.
- Entity Framework Core y SQL Server.
- ASP.NET Core Identity para hash de contrasenas, usuarios, roles y recuperacion.
- JWT Bearer para acceder a endpoints protegidos.
- Google Identity Services para autenticacion externa y validacion de ID token.
- MailKit/SMTP para el envio real de correo.
- `IHttpClientFactory` para la comunicacion interna HTTP.
- Postman para las pruebas manuales y su exportacion.

## 4. Funcionamiento

**Registro:** Auth.Api verifica los datos, crea la identidad con rol Cliente y mantiene la cuenta inactiva hasta que Usuarios.Api crea el perfil. A continuacion se solicita el correo de bienvenida a Notificaciones.Api.

**Inicio de sesion local:** se verifica la contrasena y el estado en AuthDB. Si las credenciales son validas se entrega un JWT de la aplicacion con rol y vencimiento.

**Ingreso con Google:** desde el navegador se obtiene una credencial de Google. Auth.Api la valida, identifica la cuenta mediante el identificador estable del proveedor y entrega un JWT local. No se asignan privilegios administrativos por datos de Google.

**Perfiles:** Usuarios.Api identifica al titular mediante el JWT y restringe la lectura y modificacion al propio perfil. Las sesiones se validan contra el estado del usuario administrado por Auth.Api.

**Recuperacion:** Auth.Api genera un token de ASP.NET Core Identity, solicita su envio por el servicio de notificaciones y muestra una respuesta generica. El enlace permite restablecer la contrasena si el token es valido.

**Administracion:** los usuarios con rol Administrador pueden listar cuentas, cambiar roles y habilitar/deshabilitar usuarios. Las operaciones estan protegidas y se evita inhabilitar al ultimo administrador activo.

## 5. Endpoints principales

| API | Metodo | Ruta | Uso |
|---|---|---|---|
| Auth | POST | `/api/auth/register` | Registrar cliente |
| Auth | POST | `/api/auth/login` | Autenticar localmente |
| Auth | GET | `/api/auth/google` | Abrir interfaz de ingreso con Google |
| Auth | POST | `/api/auth/google/callback` | Procesar credencial Google validada |
| Auth | GET | `/api/auth/google/vincular` | Interfaz de vinculacion protegida |
| Auth | POST | `/api/auth/solicitar-recuperacion` | Solicitar correo de recuperacion |
| Auth | POST | `/api/auth/restablecer` | Restablecer con token |
| Auth | PUT | `/api/auth/cambiar-password` | Cambiar contrasena autenticada |
| Auth | GET | `/api/admin/usuarios` | Listar cuentas (administrador) |
| Auth | PUT | `/api/admin/usuarios/{id}/rol` | Cambiar rol |
| Auth | PUT | `/api/admin/usuarios/{id}/estado` | Habilitar/deshabilitar |
| Usuarios | GET | `/api/usuarios/me` | Consultar perfil propio |
| Usuarios | PUT | `/api/usuarios/me` | Actualizar perfil propio |
| Usuarios | POST | `/api/usuarios/interno/perfiles` | Crear perfil desde Auth.Api |
| Notificaciones | POST | `/api/notificaciones/interno/enviar` | Enviar correo con credencial interna |

Algunos nombres de campos DTO y rutas internas pueden depender de la ultima version del codigo; contrastarlos con los controladores antes de dar por definitivo el README.

## 6. Requisitos para ejecutar

1. Windows con .NET SDK 10, Visual Studio compatible, SQL Server y Postman.
2. Restaurar paquetes NuGet y compilar los tres proyectos.
3. Configurar cadenas de conexion locales de `AuthDB`, `UsuariosDB` y `NotificacionesDB`.
4. Configurar los secretos de JWT, Google, SMTP y servicio interno **fuera del repositorio**, mediante User Secrets o variables de entorno.
5. Aplicar las migraciones EF Core de cada microservicio; ver [guia de bases de datos](docs/bases_de_datos.md).
6. Iniciar los tres proyectos a la vez para los flujos distribuidos.
7. Abrir Postman y ejecutar las peticiones de la coleccion exportada; ver [guia de Postman](docs/postman_y_evidencias.md).

Los valores concretos de User Secrets y credenciales no se distribuyen. Cada ejecutor debe proporcionar sus credenciales de prueba propias.

## 7. Seguridad

- Hash de contrasenas mediante ASP.NET Core Identity.
- JWT con validacion de firma, emisor, audiencia y expiracion.
- Acceso protegido mediante roles y propiedad de perfil.
- Bloqueo de cuenta tras intentos fallidos, cuando esta configurado.
- Credencial `X-Service-Key` en los endpoints internos de notificaciones y perfiles.
- Google ID token validado por el servidor; no se sustituye por el JWT local.
- Recuperacion con respuestas genericas, sin mostrar enlaces ni tokens.
- Manejo controlado de la indisponibilidad de APIs dependientes.
- Secretos fuera del repositorio; no incluir JWT, passwords ni correos privados en colecciones publicadas.

## 8. Pruebas y limitaciones

Se ejecutaron manualmente casos de registro, login, JWT, roles, perfil, Google, recuperacion y fallos de servicio. Consultar [estado de las 16 pruebas](docs/estado_pruebas.md), donde se distinguen resultados confirmados, parciales y pendientes.

La prueba de latencia mayor al timeout de `HttpClient` **no quedo demostrada** en las pruebas registradas; no se presenta como superada. El caso requiere reproducir una espera mayor al timeout y registrar cancelacion y resultado HTTP coherente.

## 9. Documentacion

- [Arquitectura editable Mermaid](docs/arquitectura.mmd)
- [Diagrama de arquitectura SVG](docs/arquitectura.svg)
- [Seguridad y secretos](docs/seguridad_y_secretos.md)
- [Exportacion Postman y evidencias](docs/postman_y_evidencias.md)
- [Migraciones / scripts SQL](docs/bases_de_datos.md)
- [Estado de las pruebas](docs/estado_pruebas.md)
- [Informe de uso de IA PDF](docs/Informe_Uso_IA_AA01_David_Montoya.pdf)

## 10. Fuentes tecnicas

- Microsoft: https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity
- Microsoft: https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets
- Microsoft: https://learn.microsoft.com/en-us/ef/core/cli/dotnet
- Google: https://developers.google.com/identity/gsi/web/guides/verify-google-id-token
- Postman: https://learning.postman.com/docs/getting-started/importing-and-exporting/exporting-data/

Proyecto academico para ejecucion local. No se incluyen secretos ni datos reales en esta documentacion.
