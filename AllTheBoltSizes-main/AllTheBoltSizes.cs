using System;
using System.Collections.Generic;
using HutongGames.PlayMaker;
using MSCLoader;
using UnityEngine;

namespace AllTheBoltSizes
{
    public enum SizingMode
    {
        Number,
        Direction,
        DirectionDescriptive
    }

    public class AllTheBoltSizes : Mod
    {
        public override string ID => "AllTheBoltSizes"; //Your mod ID (unique)
        public override string Name => "AllTheBoltSizes"; //You mod name
        public override string Author => "AToxicNinja"; //Your Username
        public override string Version => "1.1"; //Version
        public override string Description => "Display the size of the bolt/required wrench size, or if the wrench is too large, or too small. Re-written/taken from Lex's Show Bolt Size remake of wolf_vx's mod. Thats a mouthful."; //Short description of your mod

        private class FsmHookAction : FsmStateAction
        {
            public Action hook;
            public override void OnEnter()
            {
                hook?.Invoke();
                Finish();
            }
        }

        // Settings variables
        string[] dropDownValues = new string[] { "Show Bolt Size", "Show Directionality", "Show Descriptive Directionality" };

        // PlayMaker Variables
        private FsmFloat boltSize;
        private FsmString interaction;
        private FsmFloat toolWrenchSize;

        private SettingsDropDownList boltSizingList;

        // Mod instance variables
        private bool hasInjected = false;
        private string interactionText;
        private SizingMode sizingMode = SizingMode.Number;

        public override void ModSetup()
        {
            SetupFunction( Setup.OnLoad, Mod_OnLoad );
            SetupFunction( Setup.Update, Mod_Update );
            SetupFunction( Setup.ModSettings, Mod_Settings );
            SetupFunction( Setup.ModSettingsLoaded, Mod_SettingsLoaded );
        }

        private void Mod_OnLoad()
        {
            // Called once, when mod is loading after game is fully loaded
            toolWrenchSize = PlayMakerGlobals.Instance.Variables.GetFsmFloat( "ToolWrenchSize" );
            interaction = PlayMakerGlobals.Instance.Variables.GetFsmString( "GUIinteraction" );
            GameObject selectItem = GameObject.Find( "PLAYER/Pivot/AnimPivot/Camera/FPSCamera/SelectItem" );
            InjectAllFsms( selectItem, "Tools", getBoltSizeFsmFloat );
        }

        private void Mod_Settings()
        {
            // All settings should be created here. 
            // DO NOT put anything else here that settings or keybinds
            Settings.AddHeader( "Bolt Sizing Mode" );
            boltSizingList = Settings.AddDropDownList( "boltSizingList", "How should bolt sizes be conveyed?", dropDownValues, 0, settingsUpdated );
        }

        private void Mod_SettingsLoaded()
        {
            // Call some functions here to update stuff when settings values are loaded
            settingsUpdated();
        }

        private void Mod_Update()
        {
            if( !hasInjected && toolWrenchSize != null )
            {
                float _wrenchSize = toolWrenchSize.Value;
                if( _wrenchSize != 0 )
                {
                    // We must be holding wrench before this is injected so that the states/actions are active.
                    GameObject wrenchRaycast = GameObject.Find( "PLAYER/Pivot/AnimPivot/Camera/FPSCamera/2Spanner/Raycast" );
                    PlayMakerFSM[] components = wrenchRaycast.GetComponents<PlayMakerFSM>();
                    Fsm bolt = null;
                    foreach( PlayMakerFSM component in components )
                    {
                        if( component.FsmName == "Check" )
                        {
                            bolt = component.Fsm;
                            break;
                        }
                    }
                    FsmInjectMock( bolt, "State 1", checkBoltSizingCallback );
                    FsmInjectMock( bolt, "State 2", checkBoltSizingCallback );
                    hasInjected = true;
                }
                return;
            }
        }

        private void settingsUpdated()
        {
            int actualVal = boltSizingList != null ? boltSizingList.GetSelectedItemIndex() : 0;
            switch( actualVal )
            {
                case 2:
                    sizingMode = SizingMode.DirectionDescriptive;
                    break;
                case 1:
                    sizingMode = SizingMode.Direction;
                    break;
                case 0:
                default:
                    sizingMode = SizingMode.Number;
                    break;
            }
        }

        private void getBoltSizeFsmFloat()
        {
            if( boltSize == null )
            {
                GameObject wrenchRaycast = GameObject.Find( "PLAYER/Pivot/AnimPivot/Camera/FPSCamera/2Spanner/Raycast" );
                PlayMakerFSM[] components = wrenchRaycast.GetComponents<PlayMakerFSM>();
                Fsm bolt = null;
                foreach( PlayMakerFSM component in components )
                {
                    if( component.FsmName == "Check" )
                    {
                        bolt = component.Fsm;
                        break;
                    }
                }
                boltSize = bolt.GetFsmFloat( "BoltSize" );

                // Inject bolt check callback to States related to bolts would normally be done here,
                // but I keep getting errors trying to do that, as the actions aren't yet activated on the states
                // so nothing can be added/modified yet. I have changed to an approach where it is checked for in update instead.
            }
        }

        private void checkBoltSizingCallback()
        {
            // Get wrench sizing
            int currentWrenchSize = Mathf.RoundToInt( toolWrenchSize.Value * 10f );

            // Get bolt sizing
            float _tempBoltSize = boltSize.Value * 10f;
            if( _tempBoltSize == 6.5f )
            {
                // This isn't a bolt/nut, it is a screw and needs screwdriver
                return;
            }

            int currentBoltSize = Mathf.RoundToInt( _tempBoltSize );

            if( currentWrenchSize == currentBoltSize )
            {
                return; // Nothing to do, correct size
            }

            if( sizingMode == SizingMode.Number )
            {
                interactionText = $"Size {currentBoltSize}";
            }
            else if( sizingMode == SizingMode.Direction )
            {
                string direction = currentWrenchSize < currentBoltSize ? "Small" : "Big";
                interactionText = $"Wrench Too {direction}";
            }
            else if( sizingMode == SizingMode.DirectionDescriptive )
            {
                string direction = currentWrenchSize < currentBoltSize ? "Small" : "Big";
                int dist = Math.Abs( currentWrenchSize - currentBoltSize );
                string quantifier;
                if( dist > 3 )
                {
                    quantifier = "Way";
                }
                else
                {
                    quantifier = "Slightly";
                }

                interactionText = $"Wrench {quantifier} Too {direction}";
            }
            interaction.Value = interactionText;
        }

        private void FsmInjectMock( Fsm fsm, string stateName, Action callback )
        {
            bool foundState = false;
            FsmState[] states = fsm.States;
            if( states != null )
            {
                foreach( FsmState state in states )
                {
                    if( state != null && state.Name == stateName )
                    {
                        foundState = true;
                        // inject our hook action to the state machine
                        List<FsmStateAction> actions = new List<FsmStateAction>( state.Actions );
                        FsmHookAction hookAction = new FsmHookAction
                        {
                            hook = callback
                        };
                        actions.Insert( 0, hookAction );
                        state.Actions = actions.ToArray();
                    }
                }
            }
            if( !foundState )
            {
                ModConsole.Error( string.Format( "FsmInjectMock: Cannot find state <b>{0}</b>", stateName ) );
            }
        }

        private void InjectAllFsms( GameObject target, string stateName, Action hook )
        {
            if( target == null )
            {
                ModConsole.Error( "InjectAllFsms: target GameObject is null" );
                return;
            }

            PlayMakerFSM[] fsms = target.GetComponents<PlayMakerFSM>();
            bool injected = false;
            if( fsms != null )
            {
                foreach( PlayMakerFSM fsm in fsms )
                {
                    if( fsm == null || fsm.FsmStates == null )
                    {
                        continue;
                    }

                    foreach( FsmState state in fsm.FsmStates )
                    {
                        if( state != null && state.Name == stateName )
                        {
                            if( fsm.FsmInject( stateName, hook, false, 0 ) )
                            {
                                injected = true;
                            }
                        }
                    }
                }
            }

            if( !injected )
            {
                ModConsole.Error( string.Format( "InjectAllFsms: Cannot find state <b>{0}</b>", stateName ) );
            }
        }
    }
}
