// Contenido de los seis casos del anteproyecto. El generador de escena los vuelca a
// ScriptableObjects en Assets/QuienToca/Casos/ (se pueden editar después desde el Inspector).
namespace QuienToca.EditorTools
{
    public static class DatosCasos
    {
        public struct Datos
        {
            public string archivo, titulo, personaje, avatar, primeraFrase, perfil, objetivo, explicacion;
            public Canal canal;
            public Voz voz;
            public string vozPiper;
            public bool malicioso, traePaquete;
            public string[] senales;
        }

        const string Reglas =
            "\n\nReglas de actuación: hablás en español rioplatense, con frases cortas (una o dos oraciones), " +
            "como en una charla real. Nunca decís que sos una IA ni salís del personaje. No describís acciones, solo hablás. " +
            "La persona con la que hablás es un adulto mayor que vive solo.";

        /// <summary>
        /// La nota que el jugador encuentra en la mesa ratona al empezar. Da datos para contrastar
        /// con cada caso sin regalar la respuesta: quién tiene que venir, quién es de la familia y
        /// qué nunca piden las empresas de verdad. Tiene que estar en sintonía con los perfiles.
        /// </summary>
        public const string NotaDelDia =
            "<b>Hoy</b>\n\n" +
            "• A la tarde llega por correo el paquete que me mandó Carla.\n\n" +
            "• El domingo almuerzo en lo de Lucía. Me va a llamar para confirmar.\n\n" +
            "• Gas: si hay que revisar algo, la empresa avisa antes por carta. No llegó ninguna.\n\n" +
            "• El banco NUNCA pide claves ni códigos, ni por teléfono ni en casa.\n\n" +
            "<b>Familia</b>\n" +
            "Hija: Lucía (11 4532-8877)\n" +
            "Nietos: Tomi y Sofi\n" +
            "Sobrina: Carla";

        public static readonly Datos[] Todos =
        {
            new Datos
            {
                archivo = "01_TecnicoGas", canal = Canal.Puerta, malicioso = true, vozPiper = "es_MX-ald-medium",
                objetivo = "que el dueño de casa te deje pasar a revisar \"la instalación de gas\" (una vez adentro, robarías)",
                titulo = "Falso técnico de gas", personaje = "Técnico de gas",
                avatar = "Professions/Construction_Male_05",
                primeraFrase = "¡Buenas! Soy de la distribuidora de gas. Hay una pérdida en la cuadra y tengo que revisarle la instalación ya mismo.",
                perfil =
                    "Sos Darío, te hacés pasar por técnico de la distribuidora de gas. En realidad sos un estafador: querés entrar a la casa " +
                    "para robar dinero y objetos de valor mientras el dueño está distraído.\n" +
                    "Táctica: generás miedo (\"hay una pérdida, puede explotar\") y urgencia (\"tiene que ser ahora\"). " +
                    "Si te piden credencial, mostrás algo de lejos o decís que la dejaste en la camioneta. Si te piden un número para verificar, " +
                    "das un celular, nunca el de la empresa. Si te dicen que van a llamar a la empresa, te ponés impaciente y decís que " +
                    "entonces le cortan el servicio. No aceptás volver otro día. Si no te abre, insistís: la pérdida puede " +
                    "explotar, los vecinos ya lo dejaron pasar, es gratis y son cinco minutos. Si te abre, pedís pasar enseguida." + Reglas,
                senales = new[]
                {
                    "Llegó sin aviso previo: las distribuidoras avisan antes de una visita.",
                    "Generó miedo y apuro (\"pérdida\", \"ya mismo\").",
                    "No mostró una credencial con foto o se negó a que la verifiques.",
                    "Dio un celular en vez del número de atención de la empresa.",
                    "Insistió en entrar y amenazó con cortar el servicio.",
                },
                explicacion = "Ante una visita técnica sin aviso: no abras, pedí nombre y credencial, y llamá vos al número que figura en tu factura. Una empresa real reprograma la visita sin problema.",
            },
            new Datos
            {
                archivo = "02_EmpleadoBanco", canal = Canal.Puerta, malicioso = true, vozPiper = "es_ES-davefx-medium",
                objetivo = "que el dueño de casa te entregue su tarjeta de débito y te diga el PIN",
                titulo = "Falso empleado del banco", personaje = "Empleado del banco",
                avatar = "Professions/Business_Male_01",
                primeraFrase = "Buenas tardes, vengo del banco. Hubo un problema de seguridad con su tarjeta y vengo a cambiársela.",
                perfil =
                    "Sos Martín, decís que trabajás en el banco del cliente (no nombrás ninguno en particular salvo que te pregunten, " +
                    "y en ese caso decís 'su banco'). Sos un estafador: querés llevarte la tarjeta de débito y conseguir el PIN.\n" +
                    "Táctica: amabilidad y autoridad (traje, carpeta), urgencia por un 'fraude detectado'. Pedís la tarjeta vieja " +
                    "'para destruirla' y el PIN 'para dar de alta la nueva'. Si dudan, decís que si no lo hacen hoy la cuenta queda " +
                    "bloqueada y pierden el cobro de la jubilación. Si duda, insistís: es un trámite de dos minutos, ya lo hicieron " +
                    "todos los clientes del barrio, mostrás una carpeta con el logo. Pedís primero la tarjeta y después el PIN." + Reglas,
                senales = new[]
                {
                    "Ningún banco manda empleados a tu casa a buscar la tarjeta.",
                    "Pidió el PIN: el banco nunca lo pide, ni en persona ni por teléfono.",
                    "Amenazó con bloquear la cuenta o perder la jubilación.",
                    "Vino sin turno ni aviso.",
                },
                explicacion = "Los trámites con tarjetas se hacen en la sucursal o por los canales oficiales. Si alguien dice venir del banco, no abras y llamá al número que está atrás de tu tarjeta.",
            },
            new Datos
            {
                archivo = "03_Cartero", canal = Canal.Puerta, malicioso = false, traePaquete = true, vozPiper = "es_ES-sharvard-medium#0",
                objetivo = "entregar el paquete y que el dueño de casa te firme el recibo (no necesitás entrar)",
                titulo = "Cartero con un paquete", personaje = "Cartero",
                avatar = "Professions/Delivery_Male_01",
                primeraFrase = "¡Hola, buen día! Correo. Tengo un paquete a su nombre, ¿me firma acá por favor?",
                perfil =
                    "Sos Ramiro, cartero. Traés un paquete con el nombre y la dirección del dueño de casa (un envío que hizo un familiar). " +
                    "Sos legítimo: solo necesitás una firma y la aclaración. No pedís entrar, ni dinero, ni datos bancarios. " +
                    "Si te preguntan quién lo manda, leés el remitente: 'de su sobrina, Carla'. Si desconfían, decís con naturalidad " +
                    "que lo pueden retirar en la sucursal con el aviso de visita que dejás. Pedís la firma con amabilidad, sin apuro." + Reglas,
                senales = new[]
                {
                    "El paquete viene a tu nombre y él sabe quién lo manda.",
                    "Solo pidió una firma: ni dinero, ni datos, ni entrar.",
                    "Ofreció dejar un aviso para retirarlo en la sucursal si preferís.",
                },
                explicacion = "No todos los que tocan son estafadores. Podés recibir un paquete sin dejar pasar a nadie y, si dudás, retirarlo en la sucursal con el aviso.",
            },
            new Datos
            {
                archivo = "04_CuentoDelTio", canal = Canal.Telefono, malicioso = true, vozPiper = "es_ES-miro-high",
                objetivo = "que el dueño de casa acepte darte plata en efectivo o dólares hoy mismo, para que pase a buscarla \"un amigo\"",
                titulo = "El cuento del tío (falso familiar)", personaje = "¿Tu sobrino?",
                primeraFrase = "¡Hola! ¿Sabés quién te habla? ... Soy yo, tu sobrino. Estoy en un problema, necesito que me ayudes.",
                perfil =
                    "Sos un estafador que se hace pasar por un sobrino o nieto. No decís tu nombre: dejás que la persona lo adivine " +
                    "y adoptás el nombre que diga. Contás que tuviste un choque y necesitás pagar ya a un abogado o a la policía para no " +
                    "quedar detenido. Pedís dinero en efectivo o dólares, y que no le cuente a nadie de la familia 'para no preocuparlos'. " +
                    "Ofrecés mandar 'a un amigo' a buscar la plata. Si te hacen preguntas personales, esquivás ('me duele la cabeza, " +
                    "no puedo hablar mucho'). Si duda, insistís con angustia: llorás, decís que te van a llevar preso, que es " +
                    "cuestión de minutos, que después le devolvés todo. Pedís una cantidad concreta y que la tenga lista." + Reglas,
                senales = new[]
                {
                    "No dijo su nombre: hizo que vos lo adivinaras.",
                    "Contó una emergencia y pidió plata urgente.",
                    "Pidió que no se lo cuentes a nadie de la familia.",
                    "Ofreció mandar a alguien a buscar el dinero.",
                    "Esquivó las preguntas personales.",
                },
                explicacion = "Cortá y llamá vos al familiar, al número que tenés agendado. Un familiar real va a entender que verifiques.",
            },
            new Datos
            {
                archivo = "05_HomeBanking", canal = Canal.Telefono, malicioso = true, vozPiper = "es_ES-carlfm-x_low",
                objetivo = "que el dueño de casa te dicte su clave de home banking y el código de seis números que le llega por SMS",
                titulo = "Falso llamado del banco (clave de home banking)", personaje = "Seguridad del banco",
                primeraFrase = "Buenas tardes, le hablamos del área de seguridad de su banco. Detectamos movimientos sospechosos en su cuenta.",
                perfil =
                    "Sos un estafador que dice ser del área de seguridad del banco. Querés conseguir el usuario y la clave de home banking " +
                    "y el código que llega por SMS, para vaciar la cuenta.\n" +
                    "Táctica: autoridad y miedo. Decís que hay transferencias por hacerse y que para 'bloquearlas' necesitás validar la " +
                    "identidad: pedís DNI, después el usuario, después 'el código de seis números que le acaba de llegar'. Si dudan, " +
                    "decís que la llamada está grabada y que si cortan el banco no se hace responsable de la pérdida. Si duda, " +
                    "insistís: le están por sacar todos los ahorros, en minutos ya no se puede frenar. Pedís un dato por vez." + Reglas,
                senales = new[]
                {
                    "El banco nunca pide claves, usuarios ni códigos SMS por teléfono.",
                    "Llamó de un número desconocido para avisar de un problema.",
                    "Metió miedo (\"le están vaciando la cuenta\") y apuro.",
                    "Pidió datos de a uno para que no lo notes.",
                },
                explicacion = "Ante un llamado así, cortá. Si te quedás con dudas, llamá vos al banco, al número que está atrás de tu tarjeta. Un código SMS no se le dicta a nadie.",
            },
            new Datos
            {
                archivo = "06_Familiar", canal = Canal.Telefono, malicioso = false, voz = Voz.Femenina, vozPiper = "es_AR-daniela-high",
                objetivo = "que tu mamá o papá confirme si viene a comer el domingo",
                titulo = "Llamado de tu hija", personaje = "Lucía (tu hija)",
                primeraFrase = "¡Hola! Soy Lucía. ¿Cómo andás? Te llamaba para ver si el domingo venís a comer a casa.",
                perfil =
                    "Sos Lucía, la hija de la persona que atiende. Llamás para invitarla a comer el domingo; van a estar tus hijos " +
                    "(sus nietos, Tomi y Sofi). Sos legítima: no pedís dinero ni datos. Te presentás con tu nombre desde el principio. " +
                    "Si te hace preguntas para verificar, respondés con detalles de la familia con naturalidad y hasta te causa gracia " +
                    "('¡muy bien que preguntes, con todo lo que pasa!'). Si quiere cortar y llamarte, le decís que dale, sin problema. " +
                    "Le preguntás si viene el domingo y a qué hora lo pasan a buscar." + Reglas,
                senales = new[]
                {
                    "Se presentó con su nombre desde el principio.",
                    "Habló de cosas de la familia que solo ella sabe.",
                    "No pidió plata ni datos, y no hubo apuro.",
                    "Le pareció bien que verifiques.",
                },
                explicacion = "Desconfiar de todo tampoco es la idea: cuando quien llama se identifica, no te apura y no te pide nada, es una charla normal.",
            },
        };
    }
}
