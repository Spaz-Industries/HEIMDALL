using Heimdall.Domain.MultiSim;

namespace Heimdall.Msfs2020
{
    /// <summary>Curated MSFS 2020 master command palette merged with actions captured from imported XML profiles.</summary>
    public static class Msfs2020KnownCommands
    {
        #region BEGIN Public
        /// <summary>Gets the canonical MSFS 2020 command definitions across standard simulator contexts.</summary>
        public static IReadOnlyList<Msfs2020KnownCommand> All { get; } = Build();
        #endregion END Public

        #region BEGIN private helpers
        private static List<Msfs2020KnownCommand> Build()
        {
            var list = new List<Msfs2020KnownCommand>();

            Add(list, "SURFACES", CommandType.Axis,
                "KEY_AXIS_AILERONS_SET", "KEY_AXIS_ELEVATOR_SET", "KEY_AXIS_RUDDER_SET",
                "KEY_AXIS_ELEV_TRIM_SET", "KEY_AXIS_FLAPS_SET", "KEY_AXIS_SPOILER_SET",
                "KEY_AXIS_STEERING_SET");
            Add(list, "SURFACES", CommandType.Button,
                "KEY_AILERONS_LEFT", "KEY_AILERONS_RIGHT", "KEY_CENTER_AILER_RUDDER",
                "KEY_ELEV_DOWN", "KEY_ELEV_UP", "KEY_RUDDER_LEFT", "KEY_RUDDER_RIGHT",
                "KEY_RUDDER_CENTER", "KEY_SPOILERS_TOGGLE", "KEY_SPOILERS_ARM_TOGGLE",
                "KEY_TOGGLE_WATER_RUDDER");

            Add(list, "PLANE", CommandType.Button,
                "KEY_AILERON_TRIM_LEFT", "KEY_AILERON_TRIM_RIGHT",
                "KEY_ELEV_TRIM_DN", "KEY_ELEV_TRIM_UP",
                "KEY_RUDDER_TRIM_LEFT", "KEY_RUDDER_TRIM_RIGHT",
                "KEY_FLAPS_UP", "KEY_FLAPS_DOWN", "KEY_FLAPS_INCR", "KEY_FLAPS_DECR",
                "KEY_GEAR_TOGGLE", "KEY_GEAR_UP", "KEY_GEAR_DOWN",
                "KEY_TOGGLE_TAILWHEEL_LOCK", "KEY_PITOT_HEAT_TOGGLE",
                "KEY_ANTI_ICE_TOGGLE", "KEY_TOGGLE_STRUCTURAL_DEICE", "KEY_TOGGLE_PROPELLER_DEICE",
                "KEY_TOGGLE_MASTER_BATTERY", "KEY_TOGGLE_MASTER_ALTERNATOR",
                "KEY_TOGGLE_AVIONICS_MASTER", "KEY_TOGGLE_FUEL_VALVE_ALL",
                "KEY_TOGGLE_ELECT_FUEL_PUMP", "KEY_ENGINE_AUTO_START", "KEY_ENGINE_AUTO_SHUTDOWN",
                "KEY_MAGNETO_INCR", "KEY_MAGNETO_DECR", "KEY_MAGNETO_START",
                "KEY_SMOKE_TOGGLE", "KEY_TOGGLE_PUSHBACK", "KEY_TOGGLE_JETWAY");

            Add(list, "ENGINES", CommandType.Axis,
                "KEY_AXIS_THROTTLE_SET", "KEY_AXIS_THROTTLE1_SET", "KEY_AXIS_THROTTLE2_SET",
                "KEY_AXIS_THROTTLE3_SET", "KEY_AXIS_THROTTLE4_SET",
                "KEY_AXIS_PROPELLER_SET", "KEY_AXIS_PROPELLER1_SET", "KEY_AXIS_PROPELLER2_SET",
                "KEY_AXIS_MIXTURE_SET", "KEY_AXIS_MIXTURE1_SET", "KEY_AXIS_MIXTURE2_SET",
                "KEY_AXIS_CONDITION_LEVER_SET");
            Add(list, "ENGINES", CommandType.Button,
                "KEY_THROTTLE_INCR", "KEY_THROTTLE_DECR", "KEY_THROTTLE_CUT", "KEY_THROTTLE_FULL",
                "KEY_THROTTLE_REVERSE_THRUST_TOGGLE", "KEY_THROTTLE_REVERSE_THRUST_HOLD",
                "KEY_PROP_PITCH_INCR", "KEY_PROP_PITCH_DECR", "KEY_PROP_PITCH_HI", "KEY_PROP_PITCH_LO",
                "KEY_MIXTURE_INCR", "KEY_MIXTURE_DECR", "KEY_MIXTURE_RICH", "KEY_MIXTURE_LEAN",
                "KEY_TOGGLE_AFTERBURNER", "KEY_TOGGLE_FEATHER_SWITCHES",
                "KEY_INC_COWL_FLAPS", "KEY_DEC_COWL_FLAPS", "KEY_ANTI_ICE_TOGGLE_ENG1");

            Add(list, "BRAKES", CommandType.Axis,
                "KEY_AXIS_LEFT_BRAKE_SET", "KEY_AXIS_RIGHT_BRAKE_SET");
            Add(list, "BRAKES", CommandType.Button,
                "KEY_BRAKES", "KEY_BRAKES_LEFT", "KEY_BRAKES_RIGHT",
                "KEY_PARKING_BRAKES", "KEY_INCREASE_AUTOBRAKE_CONTROL", "KEY_DECREASE_AUTOBRAKE_CONTROL");

            Add(list, "AUTOPILOT", CommandType.Button,
                "KEY_AP_MASTER", "KEY_TOGGLE_FLIGHT_DIRECTOR", "KEY_YAW_DAMPER_TOGGLE",
                "KEY_AP_HDG_HOLD", "KEY_HEADING_BUG_INC", "KEY_HEADING_BUG_DEC", "KEY_HEADING_BUG_SELECT",
                "KEY_AP_ALT_HOLD", "KEY_AP_ALT_VAR_INC", "KEY_AP_ALT_VAR_DEC",
                "KEY_AP_VS_HOLD", "KEY_AP_VS_VAR_INC", "KEY_AP_VS_VAR_DEC",
                "KEY_FLIGHT_LEVEL_CHANGE", "KEY_AP_NAV1_HOLD", "KEY_AP_APR_HOLD", "KEY_AP_BC_HOLD",
                "KEY_AUTO_THROTTLE_ARM", "KEY_AP_SPD_VAR_INC", "KEY_AP_SPD_VAR_DEC",
                "KEY_AP_AIRSPEED_HOLD", "KEY_AP_MACH_HOLD", "KEY_AP_WING_LEVELER");

            Add(list, "INSTRUMENTS", CommandType.Button,
                "KEY_BAROMETRIC", "KEY_KOHLSMAN_INC", "KEY_KOHLSMAN_DEC",
                "KEY_GYRO_DRIFT_INC", "KEY_GYRO_DRIFT_DEC", "KEY_HEADING_GYRO_SET",
                "KEY_VOR1_OBI_INC", "KEY_VOR1_OBI_DEC", "KEY_VOR2_OBI_INC", "KEY_VOR2_OBI_DEC",
                "KEY_TOGGLE_GPS_DRIVES_NAV1", "KEY_XPNDR_1000_INC", "KEY_XPNDR_100_INC",
                "KEY_XPNDR_10_INC", "KEY_XPNDR_1_INC", "KEY_XPNDR_IDENT_TOGGLE");

            Add(list, "RADIO", CommandType.Button,
                "KEY_COM_STBY_RADIO_SWAP", "KEY_COM2_RADIO_SWAP",
                "KEY_COM_RADIO_WHOLE_INC", "KEY_COM_RADIO_WHOLE_DEC",
                "KEY_COM_RADIO_FRACT_INC", "KEY_COM_RADIO_FRACT_DEC",
                "KEY_NAV1_RADIO_SWAP", "KEY_NAV2_RADIO_SWAP",
                "KEY_ATC", "KEY_ATC_MENU_1", "KEY_ATC_MENU_2", "KEY_ATC_MENU_3",
                "KEY_ATC_MENU_4", "KEY_ATC_MENU_5", "KEY_ATC_MENU_6");

            Add(list, "LIGHTS", CommandType.Button,
                "KEY_ALL_LIGHTS_TOGGLE", "KEY_LANDING_LIGHTS_TOGGLE", "KEY_TOGGLE_TAXI_LIGHTS",
                "KEY_TOGGLE_NAV_LIGHTS", "KEY_TOGGLE_BEACON_LIGHTS", "KEY_STROBES_TOGGLE",
                "KEY_PANEL_LIGHTS_TOGGLE", "KEY_TOGGLE_CABIN_LIGHTS", "KEY_TOGGLE_RECOGNITION_LIGHTS",
                "KEY_TOGGLE_WING_LIGHTS", "KEY_TOGGLE_LOGO_LIGHTS", "KEY_TOGGLE_FLASHLIGHT");

            Add(list, "COCKPIT_CAMERA", CommandType.Button,
                "KEY_COCKPIT_QUICKVIEW1", "KEY_COCKPIT_QUICKVIEW2", "KEY_COCKPIT_QUICKVIEW3",
                "KEY_COCKPIT_QUICKVIEW4", "KEY_COCKPIT_QUICKVIEW5", "KEY_COCKPIT_QUICKVIEW6",
                "KEY_COCKPIT_QUICKVIEW7", "KEY_COCKPIT_QUICKVIEW8",
                "KEY_COCKPIT_LOOK_UP", "KEY_COCKPIT_LOOK_DOWN", "KEY_COCKPIT_LOOK_LEFT", "KEY_COCKPIT_LOOK_RIGHT",
                "KEY_COCKPIT_ZOOM_IN", "KEY_COCKPIT_ZOOM_OUT",
                "KEY_COCKPIT_TRANSLATE_FORWARD", "KEY_COCKPIT_TRANSLATE_BACKWARD",
                "KEY_COCKPIT_TRANSLATE_LEFT", "KEY_COCKPIT_TRANSLATE_RIGHT",
                "KEY_COCKPIT_TRANSLATE_UP", "KEY_COCKPIT_TRANSLATE_DOWN",
                "KEY_COCKPIT_FREELOOK_TOGGLE");

            Add(list, "EXTERNAL_CAMERA", CommandType.Button,
                "KEY_CHASE_QUICKVIEW1", "KEY_CHASE_QUICKVIEW2", "KEY_CHASE_QUICKVIEW3",
                "KEY_CHASE_QUICKVIEW4", "KEY_CHASE_QUICKVIEW5", "KEY_CHASE_QUICKVIEW6",
                "KEY_CHASE_QUICKVIEW7", "KEY_CHASE_QUICKVIEW8",
                "KEY_CHASE_ZOOM_IN", "KEY_CHASE_ZOOM_OUT", "KEY_CHASE_RESET");

            Add(list, "INSTRUMENTS_CAMERA", CommandType.Button,
                "KEY_COCKPIT_INSTR_UP", "KEY_COCKPIT_INSTR_DOWN",
                "KEY_COCKPIT_INSTR_LEFT", "KEY_COCKPIT_INSTR_RIGHT",
                "KEY_COCKPIT_INSTR_NEXT", "KEY_COCKPIT_INSTR_PREV");

            Add(list, "DRONE_CAMERA", CommandType.Button,
                "KEY_DRONE_TRANSLATE_FORWARD", "KEY_DRONE_TRANSLATE_BACKWARD",
                "KEY_DRONE_TRANSLATE_LEFT", "KEY_DRONE_TRANSLATE_RIGHT",
                "KEY_DRONE_TRANSLATE_UP", "KEY_DRONE_TRANSLATE_DOWN",
                "KEY_DRONE_ZOOM_IN", "KEY_DRONE_ZOOM_OUT",
                "KEY_DRONE_FOLLOW_TOGGLE", "KEY_DRONE_LOCK_TOGGLE", "KEY_DRONE_RESET");

            Add(list, "SMART_CAMERA", CommandType.Button,
                "KEY_TOGGLE_SMART_CAMERA", "KEY_SMART_CAMERA_NEXT", "KEY_SMART_CAMERA_PREVIOUS");

            Add(list, "MODES", CommandType.Button,
                "KEY_COCKPIT_RESET", "KEY_COCKPIT_EXTERNAL_VIEW_TOGGLE", "KEY_DRONE_VIEW_TOGGLE",
                "KEY_CYCLE_PILOTVIEW_NEXT", "KEY_CYCLE_PILOTVIEW_BACK",
                "KEY_COCKPIT_INSTRUMENT1", "KEY_COCKPIT_INSTRUMENT2", "KEY_COCKPIT_INSTRUMENT3",
                "KEY_COCKPIT_INSTRUMENT4", "KEY_COCKPIT_INSTRUMENT5");

            Add(list, "VR", CommandType.Button,
                "KEY_VR_MODE_TOGGLE", "KEY_VR_CAMERA_RESET", "KEY_VR_COCKPIT_FOCUS", "KEY_VR_TOOLBAR_TOGGLE");

            Add(list, "SLEW", CommandType.Button,
                "KEY_SLEW_TOGGLE", "KEY_SLEW_AHEAD_PLUS", "KEY_SLEW_AHEAD_MINUS",
                "KEY_SLEW_LEFT", "KEY_SLEW_RIGHT", "KEY_SLEW_ALTIT_PLUS", "KEY_SLEW_ALTIT_MINUS",
                "KEY_SLEW_HEADING_PLUS", "KEY_SLEW_HEADING_MINUS", "KEY_SLEW_FREEZE");

            Add(list, "MENU", CommandType.Button,
                "KEY_PAUSE_TOGGLE", "KEY_ACTIVE_PAUSE_TOGGLE", "KEY_SIM_RATE_INCR", "KEY_SIM_RATE_DECR",
                "KEY_VFR_MAP_TOGGLE", "KEY_NAVLOG_TOGGLE", "KEY_CHECKLIST_TOGGLE",
                "KEY_WEATHER_PANEL_TOGGLE", "KEY_CAMERA_PANEL_TOGGLE");

            return list;
        }

        private static void Add(List<Msfs2020KnownCommand> list, string contextName, CommandType type, params string[] actions)
        {
            foreach (var action in actions)
                list.Add(new(contextName, action, type));
        }
        #endregion END private helpers
    }
}
